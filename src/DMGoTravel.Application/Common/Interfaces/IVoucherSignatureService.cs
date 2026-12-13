namespace DMGoTravel.Application.Common.Interfaces;

public sealed record VoucherSignatureToken(
    string VerificationCode,
    string QrPayload,
    string SignatureThumbprint,
    DateTime IssuedAtUtc);

public sealed record ParsedVoucherToken(
    bool IsSignatureValid,
    string Reason,
    string ReservationNumber,
    Guid ReservationPublicId,
    DateTime IssuedAtUtc);

public interface IVoucherSignatureService
{
    VoucherSignatureToken SignVoucher(
        Guid reservationPublicId,
        string reservationNumber,
        DateTime issuedAtUtc);

    ParsedVoucherToken VerifyCode(string? code);
}
