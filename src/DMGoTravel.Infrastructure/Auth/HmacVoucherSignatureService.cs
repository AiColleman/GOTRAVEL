using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace DMGoTravel.Infrastructure.Auth;

/// <summary>
/// Firma y verificación criptográfica HMAC-SHA256 en tiempo constante para vouchers turísticos QR (Spec 016).
/// Formato compacto compatible con QR ISO/IEC 18004 Versión 5–6 (87 bytes ASCII):
/// DMGO-V1.{ReservationNumber}.{PublicId32Hex}.{UnixSeconds}.{HmacHex24}
/// </summary>
public sealed class HmacVoucherSignatureService : IVoucherSignatureService
{
    private const string Prefix = "DMGO-V1";
    private readonly byte[] _secretBytes;

    public HmacVoucherSignatureService(IConfiguration configuration, JwtKeyProvider jwtKeyProvider)
    {
        var configured = configuration["Voucher:SigningSecret"];
        if (!string.IsNullOrWhiteSpace(configured) && configured.Trim().Length >= 16)
        {
            _secretBytes = SHA256.HashData(Encoding.UTF8.GetBytes(configured.Trim()));
            return;
        }

        if (jwtKeyProvider.CreateSigningCredentials().Key is RsaSecurityKey { Rsa: not null } rsaKey)
        {
            var privateMaterial = rsaKey.Rsa.ExportPkcs8PrivateKey();
            _secretBytes = SHA256.HashData(privateMaterial);
            CryptographicOperations.ZeroMemory(privateMaterial);
            return;
        }

        var fallbackMaterial = $"dmgo-voucher-hmac-v1:{jwtKeyProvider.Options.Issuer}:{jwtKeyProvider.Options.Audience}";
        _secretBytes = SHA256.HashData(Encoding.UTF8.GetBytes(fallbackMaterial));
    }

    public VoucherSignatureToken SignVoucher(
        Guid reservationPublicId,
        string reservationNumber,
        DateTime issuedAtUtc)
    {
        var normalizedNumber = reservationNumber.Trim().ToUpperInvariant();
        var compactId = reservationPublicId.ToString("N");
        var unixSeconds = new DateTimeOffset(DateTime.SpecifyKind(issuedAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var canonical = $"{Prefix}.{normalizedNumber}.{compactId}.{unixSeconds.ToString(CultureInfo.InvariantCulture)}";

        var macHex24 = ComputeMacHex24(canonical);
        var code = $"{canonical}.{macHex24}";
        var thumbprint = $"SHA256:{macHex24[..12]}";

        return new VoucherSignatureToken(
            VerificationCode: code,
            QrPayload: code,
            SignatureThumbprint: thumbprint,
            IssuedAtUtc: DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime);
    }

    public ParsedVoucherToken VerifyCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return new ParsedVoucherToken(false, "missing_code", string.Empty, Guid.Empty, DateTime.MinValue);
        }

        var trimmed = code.Trim();
        var parts = trimmed.Split('.');
        if (parts.Length != 5 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
        {
            return new ParsedVoucherToken(false, "malformed_code", string.Empty, Guid.Empty, DateTime.MinValue);
        }

        var reservationNumber = parts[1];
        var compactId = parts[2];
        var unixPart = parts[3];
        var providedMac = parts[4].ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(reservationNumber) ||
            !Guid.TryParseExact(compactId, "N", out var publicId) ||
            !long.TryParse(unixPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixSeconds) ||
            unixSeconds <= 0 ||
            providedMac.Length != 24)
        {
            return new ParsedVoucherToken(false, "malformed_code", string.Empty, Guid.Empty, DateTime.MinValue);
        }

        var canonical = $"{Prefix}.{reservationNumber}.{compactId}.{unixPart}";
        var expectedMac = ComputeMacHex24(canonical);

        var expectedBytes = Encoding.ASCII.GetBytes(expectedMac);
        var providedBytes = Encoding.ASCII.GetBytes(providedMac);

        if (!CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
        {
            return new ParsedVoucherToken(
                false,
                "invalid_signature",
                reservationNumber,
                publicId,
                DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime);
        }

        return new ParsedVoucherToken(
            true,
            "valid",
            reservationNumber,
            publicId,
            DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime);
    }

    private string ComputeMacHex24(string canonical)
    {
        var mac = HMACSHA256.HashData(_secretBytes, Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(mac.AsSpan(0, 12));
    }
}
