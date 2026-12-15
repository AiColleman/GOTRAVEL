using System.Globalization;
using DMGoTravel.Application.Common.Exceptions;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Common.Security;
using DMGoTravel.Application.Features.Notifications;
using DMGoTravel.Domain.Modules.Identity;
using DMGoTravel.Domain.Modules.Payments;
using DMGoTravel.Domain.Modules.Reservations;
using MediatR;

namespace DMGoTravel.Application.Features.Reservations.Voucher;

public sealed record VoucherGenerationMessage(
    Guid ReservationPublicId,
    string ReservationNumber);

public sealed record ReservationReminderMessage(
    Guid ReservationPublicId,
    string ReservationNumber);

public sealed record ReservationVoucherDto(
    Guid ReservationId,
    string ReservationNumber,
    string Status,
    string OfferName,
    string DepartureStartLima,
    int Travelers,
    string Total,
    string Currency,
    string VerificationCode,
    string QrPayload,
    string SignatureThumbprint,
    DateTime IssuedAtUtc,
    bool PrewarmedByWorker);

public sealed record ReservationVoucherPdfResult(
    string FileName,
    byte[] PdfBytes,
    string SignatureThumbprint);

public sealed record VoucherVerificationResultDto(
    bool Valid,
    string Reason,
    string? ReservationNumber = null,
    string? Status = null,
    string? MaskedTraveler = null,
    string? OfferName = null,
    string? DepartureStartLima = null,
    int? Travelers = null,
    string? LodgingSummary = null,
    DateTime? IssuedAtUtc = null);

public sealed record GetReservationVoucherQuery(Guid ReservationId) : IRequest<ReservationVoucherDto>;

public sealed class GetReservationVoucherQueryHandler
    : IRequestHandler<GetReservationVoucherQuery, ReservationVoucherDto>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IAdminAccessGuard _adminAccess;
    private readonly IReservationRepository _reservations;
    private readonly IAdminReservationRepository _adminReservations;
    private readonly IVoucherSignatureService _signatures;
    private readonly IPublicReadCache _cache;
    private readonly IDateTimeProvider _clock;

    public GetReservationVoucherQueryHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IAdminAccessGuard adminAccess,
        IReservationRepository reservations,
        IAdminReservationRepository adminReservations,
        IVoucherSignatureService signatures,
        IPublicReadCache cache,
        IDateTimeProvider clock)
    {
        _currentUser = currentUser;
        _users = users;
        _adminAccess = adminAccess;
        _reservations = reservations;
        _adminReservations = adminReservations;
        _signatures = signatures;
        _cache = cache;
        _clock = clock;
    }

    public async Task<ReservationVoucherDto> Handle(
        GetReservationVoucherQuery request,
        CancellationToken cancellationToken)
    {
        var reservation = await LoadAuthorizedReservationAsync(request.ReservationId, cancellationToken);

        var cacheKey = $"meta:{reservation.PublicId:N}";
        var cached = await _cache.GetAsync<ReservationVoucherDto>("vouchers", cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached with { Status = reservation.Status.ToString().ToLowerInvariant() };
        }

        var issuedAt = reservation.ConfirmedAtUtc ?? _clock.UtcNow;
        var token = _signatures.SignVoucher(reservation.PublicId, reservation.ReservationNumber, issuedAt);
        // No sobrescribir la clave `meta:{id}` con prewarmedByWorker=false para evitar una condición de carrera
        // con PrewarmReservationVoucherCommandHandler (que pre-calienta la misma clave con prewarmedByWorker=true).
        return VoucherProjection.ToDto(reservation, token, prewarmedByWorker: false);
    }

    private async Task<Reservation> LoadAuthorizedReservationAsync(
        Guid reservationPublicId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        var user = await _users.GetByPublicIdAsync(_currentUser.UserId.Value, cancellationToken)
            ?? throw new UnauthorizedAppException();

        Reservation? reservation;
        if (user.Role == UserRole.Admin)
        {
            await _adminAccess.EnsureAdminAsync(cancellationToken);
            reservation = (await _adminReservations.GetDetailByPublicIdAsync(reservationPublicId, cancellationToken))?.Reservation;
        }
        else
        {
            reservation = await _reservations.GetByPublicIdForAccountReadOnlyAsync(
                reservationPublicId,
                user.Id,
                cancellationToken);
        }

        if (reservation is null)
        {
            throw new NotFoundAppException("La reserva no existe o no es accesible.");
        }

        if (reservation.Status is not (ReservationStatus.Confirmed or ReservationStatus.Completed))
        {
            throw new ConflictAppException(
                "voucher_not_available",
                "El voucher oficial solo se emite para reservas confirmadas o completadas.");
        }

        return reservation;
    }
}

public sealed record GetReservationVoucherPdfQuery(Guid ReservationId) : IRequest<ReservationVoucherPdfResult>;

public sealed class GetReservationVoucherPdfQueryHandler
    : IRequestHandler<GetReservationVoucherPdfQuery, ReservationVoucherPdfResult>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IAdminAccessGuard _adminAccess;
    private readonly IReservationRepository _reservations;
    private readonly IAdminReservationRepository _adminReservations;
    private readonly IVoucherSignatureService _signatures;
    private readonly IDateTimeProvider _clock;

    public GetReservationVoucherPdfQueryHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IAdminAccessGuard adminAccess,
        IReservationRepository reservations,
        IAdminReservationRepository adminReservations,
        IVoucherSignatureService signatures,
        IDateTimeProvider clock)
    {
        _currentUser = currentUser;
        _users = users;
        _adminAccess = adminAccess;
        _reservations = reservations;
        _adminReservations = adminReservations;
        _signatures = signatures;
        _clock = clock;
    }

    public async Task<ReservationVoucherPdfResult> Handle(
        GetReservationVoucherPdfQuery request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        var user = await _users.GetByPublicIdAsync(_currentUser.UserId.Value, cancellationToken)
            ?? throw new UnauthorizedAppException();

        Reservation? reservation;
        string travelerName;
        string travelerEmail;

        if (user.Role == UserRole.Admin)
        {
            await _adminAccess.EnsureAdminAsync(cancellationToken);
            var detail = await _adminReservations.GetDetailByPublicIdAsync(request.ReservationId, cancellationToken);
            reservation = detail?.Reservation;
            travelerName = detail?.Client.FullName ?? "Viajero Titular DM GO TRAVEL";
            travelerEmail = detail?.Client.Email ?? "-";
        }
        else
        {
            reservation = await _reservations.GetByPublicIdForAccountReadOnlyAsync(
                request.ReservationId,
                user.Id,
                cancellationToken);
            travelerName = user.Profile?.FullName ?? "Viajero Titular DM GO TRAVEL";
            travelerEmail = user.Email;
        }

        if (reservation is null)
        {
            throw new NotFoundAppException("La reserva no existe o no es accesible.");
        }

        if (reservation.Status is not (ReservationStatus.Confirmed or ReservationStatus.Completed))
        {
            throw new ConflictAppException(
                "voucher_not_available",
                "El voucher PDF oficial solo está disponible para reservas confirmadas o completadas.");
        }

        var issuedAt = reservation.ConfirmedAtUtc ?? _clock.UtcNow;
        var token = _signatures.SignVoucher(reservation.PublicId, reservation.ReservationNumber, issuedAt);
        var pdfBytes = VoucherPdfBuilder.Build(reservation, travelerName, travelerEmail, token);

        return new ReservationVoucherPdfResult(
            FileName: $"Voucher-Oficial-{reservation.ReservationNumber}.pdf",
            PdfBytes: pdfBytes,
            SignatureThumbprint: token.SignatureThumbprint);
    }
}

public sealed record VerifyVoucherCodeQuery(string? Code) : IRequest<VoucherVerificationResultDto>;

public sealed class VerifyVoucherCodeQueryHandler
    : IRequestHandler<VerifyVoucherCodeQuery, VoucherVerificationResultDto>
{
    private readonly IVoucherSignatureService _signatures;
    private readonly IAdminReservationRepository _adminReservations;

    public VerifyVoucherCodeQueryHandler(
        IVoucherSignatureService signatures,
        IAdminReservationRepository adminReservations)
    {
        _signatures = signatures;
        _adminReservations = adminReservations;
    }

    public async Task<VoucherVerificationResultDto> Handle(
        VerifyVoucherCodeQuery request,
        CancellationToken cancellationToken)
    {
        var parsed = _signatures.VerifyCode(request.Code);
        if (!parsed.IsSignatureValid)
        {
            return new VoucherVerificationResultDto(
                Valid: false,
                Reason: parsed.Reason);
        }

        var detail = await _adminReservations.GetDetailByPublicIdAsync(
            parsed.ReservationPublicId,
            cancellationToken);

        if (detail is null ||
            !string.Equals(detail.Reservation.ReservationNumber, parsed.ReservationNumber, StringComparison.OrdinalIgnoreCase))
        {
            return new VoucherVerificationResultDto(
                Valid: false,
                Reason: "reservation_not_found");
        }

        var res = detail.Reservation;
        var isBoardingValid = res.Status is ReservationStatus.Confirmed or ReservationStatus.Completed;
        var snap = res.OfferSnapshot;
        var lodging = res.LodgingSnapshot is not null
            ? $"{res.LodgingSnapshot.HotelName} · {res.LodgingSnapshot.RoomTypeName} ({res.LodgingSnapshot.Nights}n)"
            : null;

        return new VoucherVerificationResultDto(
            Valid: isBoardingValid,
            Reason: isBoardingValid ? "verified" : $"reservation_{res.Status.ToString().ToLowerInvariant()}",
            ReservationNumber: res.ReservationNumber,
            Status: res.Status.ToString().ToLowerInvariant(),
            MaskedTraveler: MaskTravelerName(detail.Client.FullName),
            OfferName: snap?.OfferName,
            DepartureStartLima: snap is not null
                ? snap.DepartureStartsAtUtc.AddHours(-5).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                : null,
            Travelers: snap?.Travelers ?? 1,
            LodgingSummary: lodging,
            IssuedAtUtc: parsed.IssuedAtUtc);
    }

    private static string MaskTravelerName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return "V***";
        }

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Select(p => p.Length <= 1 ? $"{p}*" : $"{char.ToUpperInvariant(p[0])}***"));
    }
}

public sealed record PrewarmReservationVoucherCommand(Guid ReservationPublicId) : IRequest<bool>;

public sealed class PrewarmReservationVoucherCommandHandler
    : IRequestHandler<PrewarmReservationVoucherCommand, bool>
{
    private readonly IAdminReservationRepository _adminReservations;
    private readonly IVoucherSignatureService _signatures;
    private readonly IPublicReadCache _cache;
    private readonly IDateTimeProvider _clock;

    public PrewarmReservationVoucherCommandHandler(
        IAdminReservationRepository adminReservations,
        IVoucherSignatureService signatures,
        IPublicReadCache cache,
        IDateTimeProvider clock)
    {
        _adminReservations = adminReservations;
        _signatures = signatures;
        _cache = cache;
        _clock = clock;
    }

    public async Task<bool> Handle(
        PrewarmReservationVoucherCommand request,
        CancellationToken cancellationToken)
    {
        var detail = await _adminReservations.GetDetailByPublicIdAsync(
            request.ReservationPublicId,
            cancellationToken);

        if (detail is null ||
            detail.Reservation.Status is not (ReservationStatus.Confirmed or ReservationStatus.Completed))
        {
            return false;
        }

        var res = detail.Reservation;
        var issuedAt = res.ConfirmedAtUtc ?? _clock.UtcNow;
        var token = _signatures.SignVoucher(res.PublicId, res.ReservationNumber, issuedAt);
        var dto = VoucherProjection.ToDto(res, token, prewarmedByWorker: true);
        await _cache.SetAsync("vouchers", $"meta:{res.PublicId:N}", dto, TimeSpan.FromHours(6), cancellationToken);
        return true;
    }
}

public sealed record ProcessReservationReminderCommand(Guid ReservationPublicId) : IRequest<bool>;

public sealed class ProcessReservationReminderCommandHandler
    : IRequestHandler<ProcessReservationReminderCommand, bool>
{
    private readonly IAdminReservationRepository _adminReservations;
    private readonly IPaymentRepository _payments;
    private readonly INotificationRepository _notifications;
    private readonly IReservationEmailNotifier _reservationEmails;
    private readonly IDateTimeProvider _clock;

    public ProcessReservationReminderCommandHandler(
        IAdminReservationRepository adminReservations,
        IPaymentRepository payments,
        INotificationRepository notifications,
        IReservationEmailNotifier reservationEmails,
        IDateTimeProvider clock)
    {
        _adminReservations = adminReservations;
        _payments = payments;
        _notifications = notifications;
        _reservationEmails = reservationEmails;
        _clock = clock;
    }

    public async Task<bool> Handle(
        ProcessReservationReminderCommand request,
        CancellationToken cancellationToken)
    {
        var detail = await _adminReservations.GetDetailByPublicIdAsync(
            request.ReservationPublicId,
            cancellationToken);

        if (detail is null ||
            detail.Client.IsDeleted ||
            string.IsNullOrWhiteSpace(detail.Client.Email))
        {
            return false;
        }

        var reservation = detail.Reservation;
        var now = _clock.UtcNow;
        if (reservation.Status != ReservationStatus.Pending || now >= reservation.PaymentDeadlineAtUtc)
        {
            return false;
        }

        var activePayment = await _payments.GetActiveByReservationIdAsync(reservation.Id, cancellationToken);
        if (activePayment is not null && activePayment.Status == PaymentStatus.Approved)
        {
            return false;
        }

        var alreadyReminded = await _notifications.ExistsDeliveryForSubjectAsync(
            "reservation.payment_reminder",
            reservation.ReservationNumber,
            cancellationToken);

        if (alreadyReminded)
        {
            return false;
        }

        await _reservationEmails.NotifyReservationPaymentReminderAsync(
            reservation,
            detail.Client.Email,
            detail.Client.FullName,
            cancellationToken);

        return true;
    }
}

internal static class VoucherProjection
{
    public static ReservationVoucherDto ToDto(
        Reservation reservation,
        VoucherSignatureToken token,
        bool prewarmedByWorker)
    {
        var snap = reservation.OfferSnapshot;
        var startLima = snap is not null
            ? snap.DepartureStartsAtUtc.AddHours(-5).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            : "Confirmada";

        return new ReservationVoucherDto(
            ReservationId: reservation.PublicId,
            ReservationNumber: reservation.ReservationNumber,
            Status: reservation.Status.ToString().ToLowerInvariant(),
            OfferName: snap?.OfferName ?? "Experiencia Turística Oficial DM GO TRAVEL",
            DepartureStartLima: startLima,
            Travelers: snap?.Travelers ?? 1,
            Total: reservation.Total.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            Currency: reservation.Total.Currency,
            VerificationCode: token.VerificationCode,
            QrPayload: token.QrPayload,
            SignatureThumbprint: token.SignatureThumbprint,
            IssuedAtUtc: token.IssuedAtUtc,
            PrewarmedByWorker: prewarmedByWorker);
    }
}
