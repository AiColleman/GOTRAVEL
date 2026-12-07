using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Infrastructure.Integrations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Payments;

/// <summary>
/// Adaptador HTTP oficial para Culqi Pagos Online v2 (POST /v2/charges).
/// Cuando Culqi:SecretKey está configurada (sk_test_... o sk_live_...) procesa cargos reales en Culqi;
/// cuando está vacía (CI o desarrollo sin credenciales) opera en modo simulado seguro (AC11).
/// </summary>
public sealed class CulqiHttpPaymentGateway : IPaymentGateway
{
    private readonly ExternalProviderOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CulqiHttpPaymentGateway> _logger;

    public CulqiHttpPaymentGateway(
        IOptions<ExternalProviderOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<CulqiHttpPaymentGateway> logger)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<PaymentGatewayResult> ProcessAsync(
        PaymentGatewayRequest request,
        CancellationToken cancellationToken = default)
    {
        var secretKey = _options.CulqiSecretKey?.Trim();
        if (string.IsNullOrWhiteSpace(secretKey) || secretKey.Contains("sample", StringComparison.OrdinalIgnoreCase))
        {
            var simRef = $"sim_{Guid.NewGuid():N}";
            _logger.LogInformation(
                "Culqi:SecretKey no configurada; pago de reserva {ReservationId} procesado en modo simulado ({Ref}).",
                request.ReservationPublicId,
                simRef);

            return new PaymentGatewayResult(
                Approved: true,
                Unknown: false,
                Provider: "simulated",
                ProviderReference: simRef,
                Status: "approved");
        }

        var sourceToken = request.SourceToken?.Trim();
        if (string.IsNullOrWhiteSpace(sourceToken))
        {
            var missingRef = $"culqi_missing_tok_{Guid.NewGuid():N}";
            _logger.LogWarning(
                "Pago Culqi rechazado localmente para reserva {ReservationId}: falta source_id (tokenId del Checkout).",
                request.ReservationPublicId);

            return new PaymentGatewayResult(
                Approved: false,
                Unknown: false,
                Provider: "culqi",
                ProviderReference: missingRef,
                Status: "rejected");
        }

        var email = string.IsNullOrWhiteSpace(request.CustomerEmail)
            ? "viajero@dmgotravel.com"
            : request.CustomerEmail.Trim();

        var amountCents = (long)Math.Round(request.Amount * 100m, 0, MidpointRounding.AwayFromZero);
        if (amountCents < 100)
        {
            amountCents = 100;
        }

        var baseUrl = string.IsNullOrWhiteSpace(_options.CulqiApiBaseUrl)
            ? "https://api.culqi.com/v2"
            : _options.CulqiApiBaseUrl.TrimEnd('/');

        var description = string.IsNullOrWhiteSpace(request.ReservationNumber)
            ? $"DM GO TRAVEL - Reserva {request.ReservationPublicId:N}"
            : $"DM GO TRAVEL - Reserva {request.ReservationNumber}";

        try
        {
            var client = _httpClientFactory.CreateClient("Culqi");
            using var httpReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/charges");
            httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
            httpReq.Content = JsonContent.Create(new
            {
                amount = amountCents,
                currency_code = string.IsNullOrWhiteSpace(request.Currency) ? "PEN" : request.Currency.Trim().ToUpperInvariant(),
                email,
                source_id = sourceToken,
                capture = true,
                description,
                metadata = new
                {
                    reservation_id = request.ReservationPublicId.ToString(),
                    reservation_number = request.ReservationNumber ?? string.Empty,
                    method = request.Method
                }
            });

            using var response = await client.SendAsync(httpReq, cancellationToken);
            var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

            var chargeId = TryExtractJsonString(rawBody, "id");
            var outcomeType = TryExtractNestedString(rawBody, "outcome", "type");
            var userMessage = TryExtractJsonString(rawBody, "user_message")
                ?? TryExtractJsonString(rawBody, "merchant_message");

            if (response.IsSuccessStatusCode)
            {
                var approved = string.IsNullOrWhiteSpace(outcomeType) ||
                               string.Equals(outcomeType, "venta_exitosa", StringComparison.OrdinalIgnoreCase);

                var reference = !string.IsNullOrWhiteSpace(chargeId)
                    ? chargeId
                    : $"chr_{Guid.NewGuid():N}";

                _logger.LogInformation(
                    "Cargo Culqi procesado para reserva {ReservationId}: ChargeId={ChargeId}, Outcome={Outcome}, Approved={Approved}.",
                    request.ReservationPublicId,
                    reference,
                    outcomeType ?? "ok",
                    approved);

                return new PaymentGatewayResult(
                    Approved: approved,
                    Unknown: false,
                    Provider: "culqi",
                    ProviderReference: reference,
                    Status: approved ? "approved" : "rejected");
            }

            var statusCode = (int)response.StatusCode;
            if (statusCode >= 500)
            {
                var unknownRef = !string.IsNullOrWhiteSpace(chargeId)
                    ? chargeId
                    : $"culqi_unk_{Guid.NewGuid():N}";

                _logger.LogWarning(
                    "Culqi devolvió HTTP {StatusCode} (estado incierto) para reserva {ReservationId}: {Message}",
                    statusCode,
                    request.ReservationPublicId,
                    Truncate(userMessage ?? rawBody, 240));

                return new PaymentGatewayResult(
                    Approved: false,
                    Unknown: true,
                    Provider: "culqi",
                    ProviderReference: unknownRef,
                    Status: "unknown");
            }

            var rejectedRef = !string.IsNullOrWhiteSpace(chargeId)
                ? chargeId
                : $"culqi_rej_{Guid.NewGuid():N}";

            _logger.LogWarning(
                "Culqi rechazó el cargo (HTTP {StatusCode}) para reserva {ReservationId}: {Message}",
                statusCode,
                request.ReservationPublicId,
                Truncate(userMessage ?? rawBody, 240));

            return new PaymentGatewayResult(
                Approved: false,
                Unknown: false,
                Provider: "culqi",
                ProviderReference: rejectedRef,
                Status: "rejected");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var unknownRef = $"culqi_unk_{Guid.NewGuid():N}";
            _logger.LogWarning(
                ex,
                "Excepción de red/timeout al invocar Culqi /v2/charges para reserva {ReservationId}; se marca como Unknown.",
                request.ReservationPublicId);

            return new PaymentGatewayResult(
                Approved: false,
                Unknown: true,
                Provider: "culqi",
                ProviderReference: unknownRef,
                Status: "unknown");
        }
    }

    private static string? TryExtractJsonString(string rawBody, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(rawBody)) return null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(propertyName, out var prop) &&
                prop.ValueKind == JsonValueKind.String)
            {
                return prop.GetString();
            }
        }
        catch (JsonException) { }
        return null;
    }

    private static string? TryExtractNestedString(string rawBody, string parentName, string childName)
    {
        if (string.IsNullOrWhiteSpace(rawBody)) return null;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(parentName, out var parent) &&
                parent.ValueKind == JsonValueKind.Object &&
                parent.TryGetProperty(childName, out var child) &&
                child.ValueKind == JsonValueKind.String)
            {
                return child.GetString();
            }
        }
        catch (JsonException) { }
        return null;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
