using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Integrations;

/// <summary>
/// Adaptador HTTP oficial para Culqi Devoluciones v2 (POST /v2/refunds).
/// Cuando Culqi:SecretKey está vacía o la transacción es simulada (sim_...), opera en modo sandbox seguro.
/// </summary>
public sealed class CulqiHttpRefundGateway : IRefundGateway
{
    private readonly ExternalProviderOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CulqiHttpRefundGateway> _logger;

    public CulqiHttpRefundGateway(
        IOptions<ExternalProviderOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<CulqiHttpRefundGateway> logger)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<RefundGatewayResult> ExecuteRefundAsync(
        RefundGatewayRequest request,
        CancellationToken cancellationToken = default)
    {
        var secretKey = _options.CulqiSecretKey?.Trim();
        var chargeId = request.ProviderTransactionId?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(secretKey) ||
            secretKey.Contains("sample", StringComparison.OrdinalIgnoreCase) ||
            chargeId.StartsWith("sim_", StringComparison.OrdinalIgnoreCase))
        {
            var refundId = $"sim_ref_{Guid.NewGuid():N}";
            return new RefundGatewayResult(
                Executed: true,
                Unknown: false,
                Provider: "culqi",
                ProviderRefundId: refundId,
                Status: "executed");
        }

        var amountCents = (long)Math.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero);
        var baseUrl = string.IsNullOrWhiteSpace(_options.CulqiApiBaseUrl)
            ? "https://api.culqi.com/v2"
            : _options.CulqiApiBaseUrl.TrimEnd('/');

        try
        {
            var client = _httpClientFactory.CreateClient("Culqi");
            using var httpReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/refunds");
            httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
            httpReq.Content = JsonContent.Create(new
            {
                amount = amountCents,
                charge_id = chargeId,
                reason = MapCulqiReason(request.Reason)
            });

            using var response = await client.SendAsync(httpReq, cancellationToken);
            var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

            var refundId = TryExtractId(rawBody);

            if (response.IsSuccessStatusCode)
            {
                refundId ??= $"ref_{Guid.NewGuid():N}";
                _logger.LogInformation(
                    "Devolución Culqi ejecutada para RefundCase={RefundCaseId}, ChargeId={ChargeId}, RefundId={RefundId}.",
                    request.RefundCaseId,
                    chargeId,
                    refundId);

                return new RefundGatewayResult(
                    Executed: true,
                    Unknown: false,
                    Provider: "culqi",
                    ProviderRefundId: refundId,
                    Status: "executed");
            }

            var statusCode = (int)response.StatusCode;
            var isServerError = statusCode >= 500;
            _logger.LogWarning(
                "Culqi devolvió HTTP {StatusCode} al ejecutar devolución para ChargeId={ChargeId}: {Body}",
                statusCode,
                chargeId,
                Truncate(rawBody, 240));

            return new RefundGatewayResult(
                Executed: false,
                Unknown: isServerError,
                Provider: "culqi",
                ProviderRefundId: refundId,
                Status: isServerError ? "unknown" : "failed",
                Error: $"Culqi HTTP {statusCode}: {Truncate(rawBody, 240)}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Excepción de red al invocar Culqi /v2/refunds para RefundCase={RefundCaseId}.",
                request.RefundCaseId);

            return new RefundGatewayResult(
                Executed: false,
                Unknown: true,
                Provider: "culqi",
                ProviderRefundId: null,
                Status: "unknown",
                Error: Truncate(ex.Message, 240));
        }
    }

    private static string MapCulqiReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return "solicitud_comprador";
        var lower = reason.Trim().ToLowerInvariant();
        if (lower.Contains("duplicad")) return "duplicado";
        if (lower.Contains("fraud")) return "fraudulento";
        return "solicitud_comprador";
    }

    private static string? TryExtractId(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody)) return null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("id", out var prop) &&
                prop.ValueKind == JsonValueKind.String)
            {
                return prop.GetString();
            }
        }
        catch (JsonException) { }
        return null;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
