using DMGoTravel.Application.Common.Exceptions;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Audit;
using DMGoTravel.Domain.Modules.Catalog;
using DMGoTravel.Domain.Modules.Exports;
using DMGoTravel.Domain.Modules.Hotels;
using DMGoTravel.Domain.Modules.Identity;
using DMGoTravel.Domain.Modules.Mobility;
using DMGoTravel.Domain.Modules.Notifications;
using DMGoTravel.Domain.Modules.Payments;
using DMGoTravel.Domain.Modules.Reports;
using DMGoTravel.Domain.Modules.Reservations;
using DMGoTravel.Infrastructure.Persistence.DataProtection;
using DMGoTravel.Infrastructure.Persistence.Idempotency;
using Microsoft.EntityFrameworkCore;

namespace DMGoTravel.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext, IUnitOfWork
{
    private readonly ICacheInvalidator? _cacheInvalidator;
    private readonly IMessageBusPublisher? _messageBusPublisher;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ICacheInvalidator? cacheInvalidator = null,
        IMessageBusPublisher? messageBusPublisher = null)
        : base(options)
    {
        _cacheInvalidator = cacheInvalidator;
        _messageBusPublisher = messageBusPublisher;
    }

    // Identity
    public DbSet<User> Users => Set<User>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    // Catalog
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<TourDeparture> TourDepartures => Set<TourDeparture>();
    public DbSet<OfferItineraryDay> OfferItineraryDays => Set<OfferItineraryDay>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    // Hotels
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<HotelService> HotelServices => Set<HotelService>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<RoomInventoryNight> RoomInventoryNights => Set<RoomInventoryNight>();
    public DbSet<LodgingProposal> LodgingProposals => Set<LodgingProposal>();

    // Reservations
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationOfferSnapshot> ReservationOfferSnapshots => Set<ReservationOfferSnapshot>();
    public DbSet<ReservationLodgingSnapshot> ReservationLodgingSnapshots => Set<ReservationLodgingSnapshot>();
    public DbSet<ReservationHold> ReservationHolds => Set<ReservationHold>();

    // Payments
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
    public DbSet<ExternalPayment> ExternalPayments => Set<ExternalPayment>();
    public DbSet<RefundCase> RefundCases => Set<RefundCase>();
    public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents => Set<ProcessedWebhookEvent>();

    // Notifications
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<NotificationIncident> NotificationIncidents => Set<NotificationIncident>();

    // Idempotency
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    // Audit
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PendingAuditEntry> PendingAuditEntries => Set<PendingAuditEntry>();

    // Exports
    public DbSet<ExportJob> ExportJobs => Set<ExportJob>();

    // Reports
    public DbSet<ReportSnapshot> ReportSnapshots => Set<ReportSnapshot>();

    // Mobility
    public DbSet<MobilityItem> MobilityItems => Set<MobilityItem>();

    // ASP.NET Core Data Protection (anillo de claves persistente fuera del disco efímero)
    public DbSet<DataProtectionKeyRecord> DataProtectionKeys => Set<DataProtectionKeyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Aplica todas las configuraciones fluidas de entidades conforme a MD-01
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var touchesCatalog = ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            (e.Entity is Offer or TourDeparture or OfferItineraryDay ||
             (e.Entity is MediaAsset maCatalog && maCatalog.OfferId.HasValue)));

        var touchesMobility = ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            (e.Entity is MobilityItem ||
             (e.Entity is MediaAsset maMobility && maMobility.MobilityItemId.HasValue)));

        var touchesHotels = ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            (e.Entity is Hotel or HotelService or RoomType or RoomInventoryNight or LodgingProposal or ReservationHold ||
             (e.Entity is MediaAsset maHotel && maHotel.HotelId.HasValue)));

        var hasNewOutboxWork = ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added &&
            (e.Entity is NotificationDelivery nd && nd.Status == NotificationDelivery.StatusPending ||
             e.Entity is PendingAuditEntry pa && pa.Status == PendingAuditEntry.StatusPending));

        try
        {
            var result = await base.SaveChangesAsync(cancellationToken);
            if (touchesCatalog)
            {
                _cacheInvalidator?.InvalidateCatalog();
            }

            if (touchesMobility)
            {
                _cacheInvalidator?.InvalidateMobility();
            }

            if (touchesHotels)
            {
                _cacheInvalidator?.InvalidateHotels();
            }

            if (hasNewOutboxWork)
            {
                _messageBusPublisher?.SignalOutboxPendingWork();
            }

            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictAppException();
        }
    }
}
