using Amazon;
using Amazon.Extensions.NETCore.Setup;
using Amazon.S3;
using DMGoTravel.Application.Common.Idempotency;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Infrastructure.Auth;
using DMGoTravel.Infrastructure.Integrations;
using DMGoTravel.Infrastructure.Messaging;
using DMGoTravel.Infrastructure.Payments;
using DMGoTravel.Infrastructure.Persistence;
using DMGoTravel.Infrastructure.Persistence.Caching;
using DMGoTravel.Infrastructure.Persistence.Exports;
using DMGoTravel.Infrastructure.Persistence.Idempotency;
using DMGoTravel.Infrastructure.Persistence.Repositories;
using DMGoTravel.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.AddSingleton<CacheMetricsTracker>();
        services.AddSingleton<MemoryEpochTracker>();
        services.AddSingleton<MemoryCacheInvalidator>();
        services.AddSingleton<MemoryPublicReadCache>();
        services.AddOptions<CatalogCacheOptions>()
            .Configure<IConfiguration>((options, cfg) =>
            {
                options.Enabled = cfg.GetValue("Caching:EnablePublicCatalogCache", true);
                options.TtlSeconds = cfg.GetValue("Caching:PublicCatalogTtlSeconds", 30);
            });
        services.AddOptions<RedisCacheOptions>()
            .Configure<IConfiguration>((options, cfg) =>
            {
                options.Provider = cfg["Caching:Provider"] ?? "Memory";
                options.Enabled = cfg.GetValue("Caching:EnablePublicCatalogCache", true);
                options.TtlSeconds = cfg.GetValue("Caching:PublicCatalogTtlSeconds", 30);
                options.ConnectionString = cfg["Redis:ConnectionString"] ?? string.Empty;
                options.InstancePrefix = cfg["Redis:InstancePrefix"] ?? "dmgo:v1:";
                options.OperationTimeoutMs = cfg.GetValue("Redis:OperationTimeoutMs", 200);
            });

        services.AddSingleton<RedisConnectionProvider>();
        services.AddSingleton<RedisPublicReadCache>();
        services.AddSingleton<RedisCacheInvalidator>();

        services.AddSingleton<IPublicReadCache>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
            return string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<RedisPublicReadCache>()
                : sp.GetRequiredService<MemoryPublicReadCache>();
        });

        services.AddSingleton<ICacheInvalidator>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
            return string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<RedisCacheInvalidator>()
                : sp.GetRequiredService<MemoryCacheInvalidator>();
        });

        services.AddOptions<RateLimitingOptions>()
            .Configure<IConfiguration>((options, cfg) =>
            {
                options.Enabled = cfg.GetValue("RateLimiting:Enabled", true);
                options.WindowSeconds = cfg.GetValue("RateLimiting:WindowSeconds", 60);
                options.LoginPermitLimit = cfg.GetValue("RateLimiting:LoginPermitLimit", 15);
                options.RegisterPermitLimit = cfg.GetValue("RateLimiting:RegisterPermitLimit", 10);
                options.ForgotPasswordPermitLimit = cfg.GetValue("RateLimiting:ForgotPasswordPermitLimit", 8);
                options.CreateReservationPermitLimit = cfg.GetValue("RateLimiting:CreateReservationPermitLimit", 12);
            });
        services.AddSingleton<IDistributedRateLimiter, DistributedRateLimiter>();

        services.AddSingleton<MemoryTrendingTracker>();
        services.AddSingleton<RedisTrendingTracker>();
        services.AddSingleton<ITrendingTracker>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
            return string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<RedisTrendingTracker>()
                : sp.GetRequiredService<MemoryTrendingTracker>();
        });

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<JwtKeyProvider>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IVoucherSignatureService, HmacVoucherSignatureService>();
        services.AddSingleton<IPasswordHasher, PasswordHasherService>();
        services.AddHttpClient("Culqi", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
        });
        services.AddSingleton<IPaymentGateway, CulqiHttpPaymentGateway>();
        services.AddSingleton<IRefundGateway, CulqiHttpRefundGateway>();
        services.AddHttpClient("Resend", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddSingleton<IEmailSender, ResendHttpEmailSender>();
        services.AddSingleton<IWebhookSignatureVerifier, HmacWebhookSignatureVerifier>();

        services.Configure<S3MediaOptions>(configuration.GetSection(S3MediaOptions.SectionName));
        var mediaProvider = configuration["Media:Provider"] ?? "Local";
        if (string.Equals(mediaProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            var s3Bucket = configuration["S3Media:BucketName"];
            if (string.IsNullOrWhiteSpace(s3Bucket))
            {
                throw new InvalidOperationException(
                    "S3Media:BucketName es obligatorio cuando Media:Provider está configurado en S3.");
            }

            var s3Region = configuration["S3Media:Region"] ?? "sa-east-1";
            services.AddAWSService<IAmazonS3>(new AWSOptions
            {
                Region = RegionEndpoint.GetBySystemName(s3Region)
            });
            services.AddSingleton<IMediaStorage, S3MediaStorage>();
        }
        else
        {
            services.AddSingleton<IMediaStorage, LocalSandboxMediaStorage>();
        }

        services.AddSingleton<IDevEmailTokenStore, DevEmailTokenStore>();

        services.Configure<GoogleOAuthOptions>(configuration.GetSection(GoogleOAuthOptions.SectionName));
        services.AddHttpClient("GoogleOAuth", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddSingleton<IGoogleOAuthService, GoogleOAuthService>();

        services.Configure<ExternalProviderOptions>(options =>
        {
            var culqiSecretKey = configuration["Culqi:SecretKey"] ?? configuration["Culqi:PrivateKey"];
            if (!string.IsNullOrWhiteSpace(culqiSecretKey))
            {
                options.CulqiSecretKey = culqiSecretKey;
            }

            var culqiApiBaseUrl = configuration["Culqi:ApiBaseUrl"];
            if (!string.IsNullOrWhiteSpace(culqiApiBaseUrl))
            {
                options.CulqiApiBaseUrl = culqiApiBaseUrl;
            }

            var culqiSecret = configuration["Culqi:WebhookSecret"];
            if (!string.IsNullOrWhiteSpace(culqiSecret))
            {
                options.CulqiWebhookSecret = culqiSecret;
            }

            var resendSecret = configuration["Resend:WebhookSecret"];
            if (!string.IsNullOrWhiteSpace(resendSecret))
            {
                options.ResendWebhookSecret = resendSecret;
            }

            var resendApiKey = configuration["Resend:ApiKey"];
            if (!string.IsNullOrWhiteSpace(resendApiKey))
            {
                options.ResendApiKey = resendApiKey;
            }

            var resendEndpoint = configuration["Resend:ApiEndpoint"];
            if (!string.IsNullOrWhiteSpace(resendEndpoint))
            {
                options.ResendApiEndpoint = resendEndpoint;
            }

            var fromEmail = configuration["Resend:FromEmail"];
            if (!string.IsNullOrWhiteSpace(fromEmail))
            {
                options.ResendFromEmail = fromEmail;
            }

            var frontendBase = configuration["Resend:FrontendBaseUrl"] ?? configuration["GoogleOAuth:FrontendBaseUrl"];
            if (!string.IsNullOrWhiteSpace(frontendBase))
            {
                options.FrontendBaseUrl = frontendBase;
            }

            var mediaRoot = configuration["Media:LocalStoragePath"] ?? configuration["R2:LocalStoragePath"];
            if (!string.IsNullOrWhiteSpace(mediaRoot))
            {
                options.LocalMediaRootPath = mediaRoot;
            }
        });

        services.Configure<IdempotencyOptions>(options =>
        {
            options.RetentionHours = configuration.GetValue(
                "OperationalParameters:IdempotencyKeyRetentionHours",
                options.RetentionHours);
        });

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection es obligatorio para iniciar la API.");
        }

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                npgsqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            }));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAdminClientRepository, AdminClientRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<OfferRepository>();
        services.AddScoped<IOfferRepository>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
            if (string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase))
            {
                return sp.GetRequiredService<OfferRepository>();
            }

            return new CachedOfferRepository(
                sp.GetRequiredService<OfferRepository>(),
                sp.GetRequiredService<IMemoryCache>(),
                sp.GetRequiredService<ICacheInvalidator>(),
                sp.GetRequiredService<IOptions<CatalogCacheOptions>>());
        });
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IAdminReservationRepository, AdminReservationRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IPendingAuditRepository, PendingAuditRepository>();
        services.AddScoped<IExportRepository, ExportRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<MobilityRepository>();
        services.AddScoped<IMobilityRepository>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
            if (string.Equals(opts.Provider, "Redis", StringComparison.OrdinalIgnoreCase))
            {
                return sp.GetRequiredService<MobilityRepository>();
            }

            return new CachedMobilityRepository(
                sp.GetRequiredService<MobilityRepository>(),
                sp.GetRequiredService<IMemoryCache>(),
                sp.GetRequiredService<ICacheInvalidator>(),
                sp.GetRequiredService<IOptions<CatalogCacheOptions>>());
        });
        services.AddScoped<IHotelRepository, HotelRepository>();
        services.AddScoped<IRefundRepository, RefundRepository>();
        services.AddScoped<IWebhookEventRepository, WebhookEventRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IMediaRepository, MediaRepository>();

        services.AddOptions<MessagingOptions>()
            .Configure<IConfiguration>((options, cfg) =>
            {
                options.Provider = cfg["Messaging:Provider"] ?? "InProcess";
                options.OutboxRelayPollSeconds = cfg.GetValue("Messaging:OutboxRelayPollSeconds", 2);
                options.ConnectionString = cfg["RabbitMq:ConnectionString"] ?? string.Empty;
                options.ExchangeName = cfg["RabbitMq:ExchangeName"] ?? "dmgo.events";
                options.PrefetchCount = cfg.GetValue<ushort>("RabbitMq:PrefetchCount", 10);
                options.MaxRetries = cfg.GetValue("RabbitMq:MaxRetries", 5);
                options.ReminderDelayTtlMs = cfg.GetValue("RabbitMq:ReminderDelayTtlMs", 600_000);
            });

        services.AddSingleton<OutboxWakeupSignal>();
        services.AddSingleton<RabbitMqConnectionProvider>();
        services.AddSingleton<RabbitMqMessagePublisher>();
        services.AddSingleton<NoOpMessageBusPublisher>();
        services.AddSingleton<IMessageBusPublisher>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<MessagingOptions>>().Value;
            return opts.IsRabbitMqEnabled
                ? sp.GetRequiredService<RabbitMqMessagePublisher>()
                : sp.GetRequiredService<NoOpMessageBusPublisher>();
        });

        services.AddSingleton<IInfrastructureHealthProbe, InfrastructureHealthProbe>();
        services.AddSingleton<IInfrastructureObservabilityService, InfrastructureObservabilityService>();

        services.AddHostedService<IdempotencyCleanupService>();
        services.AddHostedService<ExportCleanupService>();
        services.AddHostedService<ReservationExpiryWorker>();
        services.AddHostedService<PendingAuditRecoveryWorker>();
        services.AddHostedService<NotificationDispatchWorker>();
        services.AddHostedService<OutboxRelayWorker>();
        services.AddHostedService<RabbitMqNotificationConsumer>();
        services.AddHostedService<RabbitMqPendingAuditConsumer>();
        services.AddHostedService<RabbitMqReservationExpiryConsumer>();
        services.AddHostedService<RabbitMqVoucherConsumer>();
        services.AddHostedService<RabbitMqReservationReminderConsumer>();

        return services;
    }
}
