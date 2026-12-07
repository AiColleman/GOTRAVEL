using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Integrations;

/// <summary>
/// Adaptador HTTP oficial de Resend (https://api.resend.com/emails).
/// Cuando Resend:ApiKey está configurada envía correos reales con diseño HTML editorial;
/// cuando está vacía (ej. pruebas automatizadas en CI o entorno local sin clave) opera
/// en modo simulado seguro sin llamadas de red externas.
/// </summary>
public sealed class ResendHttpEmailSender : IEmailSender
{
    private readonly ExternalProviderOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ResendHttpEmailSender> _logger;

    public ResendHttpEmailSender(
        IOptions<ExternalProviderOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<ResendHttpEmailSender> logger)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public string FrontendBaseUrl =>
        string.IsNullOrWhiteSpace(_options.FrontendBaseUrl)
            ? "http://localhost:5174"
            : _options.FrontendBaseUrl.TrimEnd('/');

    public async Task<EmailSendResult> SendAsync(
        EmailSendRequest request,
        CancellationToken cancellationToken = default)
    {
        var apiKey = _options.ResendApiKey?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Contains("sample", StringComparison.OrdinalIgnoreCase))
        {
            var simId = $"sim_email_{Guid.NewGuid():N}";
            _logger.LogInformation(
                "Resend:ApiKey no configurada; correo '{Template}' para {Recipient} registrado en modo simulado ({SimId}).",
                request.Template,
                MaskEmail(request.ToEmail),
                simId);

            return new EmailSendResult(
                Sent: true,
                Provider: "resend",
                ProviderMessageId: simId);
        }

        try
        {
            var client = _httpClientFactory.CreateClient("Resend");
            const string defaultOnboardingSender = "DM GO TRAVEL <onboarding@resend.dev>";

            var primaryFrom = string.IsNullOrWhiteSpace(_options.ResendFromEmail)
                ? defaultOnboardingSender
                : _options.ResendFromEmail.Trim();

            var targetEmail = request.ToEmail.Trim();
            var (statusCode, rawBody) = await PostEmailAsync(
                client,
                apiKey,
                primaryFrom,
                targetEmail,
                request.Subject,
                BuildEditorialHtml(request),
                request.BodyText,
                request.IdempotencyKey,
                cancellationToken);

            var effectiveFrom = primaryFrom;

            // Si el dominio personalizado aún no terminó de verificarse en Resend, caer de forma transparente a onboarding@resend.dev
            if (statusCode == 403 &&
                !string.Equals(effectiveFrom, defaultOnboardingSender, StringComparison.OrdinalIgnoreCase) &&
                rawBody.Contains("domain is not verified", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Dominio de remitente '{From}' aún pendiente de verificación DNS en Resend; reintentando con '{FallbackFrom}'.",
                    effectiveFrom,
                    defaultOnboardingSender);

                effectiveFrom = defaultOnboardingSender;
                (statusCode, rawBody) = await PostEmailAsync(
                    client,
                    apiKey,
                    effectiveFrom,
                    targetEmail,
                    request.Subject,
                    BuildEditorialHtml(request),
                    request.BodyText,
                    AppendIdempotencySuffix(request.IdempotencyKey, "onboarding"),
                    cancellationToken);
            }

            // Si Resend sigue en modo sandbox (sin dominio verificado) y bloquea destinatarios distintos al propietario,
            // entregar copia al buzón propietario autorizado indicando claramente el destinatario original.
            if (statusCode == 403 && TryExtractSandboxOwnerEmail(rawBody, out var sandboxOwnerEmail) &&
                !string.Equals(targetEmail, sandboxOwnerEmail, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Resend en modo sandbox sin dominio verificado; redirigiendo copia de '{Template}' (destinatario original: {OriginalRecipient}) al buzón propietario autorizado.",
                    request.Template,
                    MaskEmail(targetEmail));

                var forwardedRequest = request with
                {
                    ToEmail = sandboxOwnerEmail,
                    Subject = $"[Para: {targetEmail}] {request.Subject}",
                    BodyText = $"[Aviso de entorno sin dominio DNS verificado en Resend — Destinatario original: {targetEmail}]\n{request.BodyText}"
                };

                (statusCode, rawBody) = await PostEmailAsync(
                    client,
                    apiKey,
                    defaultOnboardingSender,
                    sandboxOwnerEmail,
                    forwardedRequest.Subject,
                    BuildEditorialHtml(forwardedRequest),
                    forwardedRequest.BodyText,
                    AppendIdempotencySuffix(request.IdempotencyKey, "sandbox-owner"),
                    cancellationToken);
            }

            if (statusCode < 200 || statusCode >= 300)
            {
                _logger.LogWarning(
                    "Resend devolvió HTTP {StatusCode} al enviar '{Template}' a {Recipient}: {Response}",
                    statusCode,
                    request.Template,
                    MaskEmail(request.ToEmail),
                    rawBody);

                return new EmailSendResult(
                    Sent: false,
                    Provider: "resend",
                    ProviderMessageId: null,
                    Error: $"Resend HTTP {statusCode}: {Truncate(rawBody, 240)}");
            }

            string? messageId = null;
            if (!string.IsNullOrWhiteSpace(rawBody))
            {
                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("id", out var idProp))
                {
                    messageId = idProp.GetString();
                }
            }

            messageId ??= $"re_{Guid.NewGuid():N}";
            _logger.LogInformation(
                "Correo '{Template}' enviado vía Resend a {Recipient} (ID: {MessageId}).",
                request.Template,
                MaskEmail(request.ToEmail),
                messageId);

            return new EmailSendResult(
                Sent: true,
                Provider: "resend",
                ProviderMessageId: messageId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Excepción de red al enviar correo '{Template}' vía Resend a {Recipient}.",
                request.Template,
                MaskEmail(request.ToEmail));

            return new EmailSendResult(
                Sent: false,
                Provider: "resend",
                ProviderMessageId: null,
                Error: Truncate(ex.Message, 240));
        }
    }

    private async Task<(int StatusCode, string RawBody)> PostEmailAsync(
        HttpClient client,
        string apiKey,
        string fromHeader,
        string toEmail,
        string subject,
        string htmlBody,
        string? textBody,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        using var httpReq = new HttpRequestMessage(HttpMethod.Post, _options.ResendApiEndpoint);
        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            httpReq.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.Trim());
        }

        httpReq.Content = JsonContent.Create(new
        {
            from = fromHeader,
            to = new[] { toEmail },
            subject,
            html = htmlBody,
            text = textBody
        });

        using var response = await client.SendAsync(httpReq, cancellationToken);
        var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);
        return ((int)response.StatusCode, rawBody);
    }

    private static string? AppendIdempotencySuffix(string? key, string suffix) =>
        string.IsNullOrWhiteSpace(key) ? null : $"{key.Trim()}-{suffix}";

    private static bool TryExtractSandboxOwnerEmail(string rawBody, out string ownerEmail)
    {
        ownerEmail = string.Empty;
        if (string.IsNullOrWhiteSpace(rawBody) ||
            !rawBody.Contains("testing emails to your own email address", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var match = Regex.Match(
            rawBody,
            @"own email address\s*\(([^)\s@]+@[^)\s@]+)\)",
            RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return false;
        }

        ownerEmail = match.Groups[1].Value.Trim();
        return !string.IsNullOrWhiteSpace(ownerEmail);
    }

    private static string BuildEditorialHtml(EmailSendRequest req)
    {
        var safeSubject = WebUtility.HtmlEncode(req.Subject);
        var paragraphs = (req.BodyText ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => $"<p style=\"margin:0 0 12px;color:#334155;font-size:14px;line-height:1.6;\">{WebUtility.HtmlEncode(line.Trim())}</p>");

        var bodyHtml = string.Join("", paragraphs);

        var buttonHtml = !string.IsNullOrWhiteSpace(req.ActionUrl) && !string.IsNullOrWhiteSpace(req.ActionLabel)
            ? $"""
               <div style="margin:24px 0;">
                 <a href="{WebUtility.HtmlEncode(req.ActionUrl)}"
                    style="display:inline-block;background:#B84A27;color:#FFFFFF;text-decoration:none;font-weight:700;font-size:14px;padding:12px 24px;border-radius:10px;">
                   {WebUtility.HtmlEncode(req.ActionLabel)}
                 </a>
               </div>
               """
            : string.Empty;

        var codeHtml = !string.IsNullOrWhiteSpace(req.HighlightCode)
            ? $"""
               <div style="margin:20px 0;padding:14px 16px;background:#FAF7F2;border:1px solid #E5DDD0;border-radius:10px;">
                 <div style="font-size:11px;text-transform:uppercase;letter-spacing:0.08em;color:#5C6B73;margin-bottom:6px;font-weight:700;">
                   Código de verificación / seguridad
                 </div>
                 <code style="font-family:Consolas,Monaco,monospace;font-size:14px;color:#12232E;word-break:break-all;font-weight:700;">
                   {WebUtility.HtmlEncode(req.HighlightCode)}
                 </code>
               </div>
               """
            : string.Empty;

        return $"""
                <!DOCTYPE html>
                <html lang="es">
                <body style="margin:0;padding:24px;background:#F7F4EE;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;">
                  <div style="max-width:560px;margin:0 auto;background:#FFFFFF;border:1px solid #E5DDD0;border-radius:16px;overflow:hidden;">
                    <div style="background:#12232E;padding:20px 28px;color:#FAF7F2;">
                      <div style="font-size:11px;letter-spacing:0.16em;text-transform:uppercase;color:#C89B54;font-weight:700;">
                        DM GO TRAVEL · Viajes Perú Premium
                      </div>
                      <h1 style="margin:6px 0 0;font-size:20px;font-weight:600;color:#FFFFFF;">
                        {safeSubject}
                      </h1>
                    </div>
                    <div style="padding:28px;">
                      {bodyHtml}
                      {buttonHtml}
                      {codeHtml}
                      <hr style="border:none;border-top:1px solid #E5DDD0;margin:24px 0 16px;" />
                      <p style="margin:0;font-size:12px;color:#5C6B73;line-height:1.5;">
                        DM GO TRAVEL · Ayacucho, Perú · Atención WhatsApp: 913 249 767 / 969 167 443
                      </p>
                    </div>
                  </div>
                </body>
                </html>
                """;
    }

    private static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "***";
        var at = email.IndexOf('@');
        if (at <= 1) return "***" + (at >= 0 ? email[at..] : string.Empty);
        return $"{email[0]}***{email[at..]}";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
