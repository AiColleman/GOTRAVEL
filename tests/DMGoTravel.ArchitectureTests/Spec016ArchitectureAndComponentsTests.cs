using System.Text;
using DMGoTravel.Application.Features.Reservations.Voucher;
using DMGoTravel.Domain.Common;
using DMGoTravel.Domain.Modules.Reservations;
using DMGoTravel.Infrastructure.Auth;
using DMGoTravel.Infrastructure.Messaging;
using DMGoTravel.Infrastructure.Persistence.Caching;
using DMGoTravel.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DMGoTravel.ArchitectureTests;

public sealed class Spec016ArchitectureAndComponentsTests
{
    [Fact(DisplayName = "BT-16-01: HmacVoucherSignatureService firma tokens DMGO-V1 compatibles con QR ISO Versión 5 y rechaza alteraciones")]
    public void HmacVoucherSignatureService_ShouldSignAndRejectTampering()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Voucher:SigningSecret"] = "spec-016-unit-test-voucher-secret-2026"
            })
            .Build();

        using var jwtKeys = new JwtKeyProvider(config, new FakeHostEnvironment());
        var service = new HmacVoucherSignatureService(config, jwtKeys);

        var resId = Guid.Parse("a1b2c3d4-e5f6-4789-a1b2-c3d4e5f64789");
        var issuedAt = new DateTime(2026, 12, 12, 18, 30, 0, DateTimeKind.Utc);

        var signed = service.SignVoucher(resId, "R-12345678", issuedAt);
        signed.VerificationCode.Should().StartWith("DMGO-V1.R-12345678.");
        signed.VerificationCode.Length.Should().BeLessThanOrEqualTo(100);

        var verified = service.VerifyCode(signed.VerificationCode);
        verified.IsSignatureValid.Should().BeTrue();
        verified.ReservationPublicId.Should().Be(resId);
        verified.ReservationNumber.Should().Be("R-12345678");

        var tamperedChar = signed.VerificationCode[^1] == 'F' ? '0' : 'F';
        var tampered = signed.VerificationCode[..^1] + tamperedChar;
        var rejected = service.VerifyCode(tampered);
        rejected.IsSignatureValid.Should().BeFalse();
        rejected.Reason.Should().Be("invalid_signature");
    }

    [Fact(DisplayName = "BT-16-02: VoucherPdfBuilder genera documento %PDF-1.4 autónomo con matriz QR ISO/IEC 18004 vectorial")]
    public void VoucherPdfBuilder_ShouldProduceValidPdf14WithVectorQrRectangles()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Voucher:SigningSecret"] = "spec-016-pdf-builder-secret-key-2026"
            })
            .Build();

        using var jwtKeys = new JwtKeyProvider(config, new FakeHostEnvironment());
        var signer = new HmacVoucherSignatureService(config, jwtKeys);

        var now = new DateTime(2026, 12, 12, 15, 0, 0, DateTimeKind.Utc);
        var snapshot = new ReservationOfferSnapshot(
            "tour",
            "Aguas Turquesas de Millpu Full Day",
            now.AddDays(5),
            now.AddDays(5).AddHours(10),
            2,
            Money.Create(160m));

        var reservation = Reservation.Create(
            "R-87654321",
            accountId: 10,
            departureId: 20,
            offerId: 30,
            offerSnapshot: snapshot,
            lodgingSnapshot: null,
            holds: [ReservationHold.CreateForTour(20, 2)],
            nowUtc: now);

        reservation.ConfirmPayment(now.AddMinutes(2));

        var token = signer.SignVoucher(reservation.PublicId, reservation.ReservationNumber, now.AddMinutes(2));
        var pdfBytes = VoucherPdfBuilder.Build(reservation, "Camila Mendoza", "camila@dmgotravel.pe", token);

        var ascii = Encoding.ASCII.GetString(pdfBytes);
        ascii.Should().StartWith("%PDF-1.4\n");
        ascii.Should().Contain("DM GO TRAVEL - VOUCHER TURISTICO OFICIAL #R-87654321");
        ascii.Should().Contain("Aguas Turquesas de Millpu Full Day");
        ascii.Should().Contain("re f\n");
        ascii.TrimEnd().Should().EndWith("%%EOF");
    }

    [Fact(DisplayName = "BT-16-03: DistributedRateLimiter aplica cuota por ventana, informa RetryAfterSeconds y RabbitMqTopology declara las 5 tuberías")]
    public async Task DistributedRateLimiter_AndTopology_ShouldBehaveDeterministically()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var redisOpts = Options.Create(new RedisCacheOptions { Provider = "Memory" });
        var rateOpts = Options.Create(new RateLimitingOptions
        {
            Enabled = true,
            WindowSeconds = 60,
            LoginPermitLimit = 2
        });
        using var redisConn = new RedisConnectionProvider(redisOpts, NullLogger<RedisConnectionProvider>.Instance);
        var limiter = new DistributedRateLimiter(
            redisConn,
            memory,
            redisOpts,
            rateOpts,
            new DateTimeProvider(),
            NullLogger<DistributedRateLimiter>.Instance);

        var ct = TestContext.Current.CancellationToken;
        var first = await limiter.EvaluateAsync("auth.login", "ip:198.51.100.10", ct);
        var second = await limiter.EvaluateAsync("auth.login", "ip:198.51.100.10", ct);
        var third = await limiter.EvaluateAsync("auth.login", "ip:198.51.100.10", ct);

        first.IsAllowed.Should().BeTrue();
        second.IsAllowed.Should().BeTrue();
        third.IsAllowed.Should().BeFalse();
        third.RetryAfterSeconds.Should().BeGreaterThan(0);

        var tracker = new MemoryTrendingTracker();
        var offerA = Guid.NewGuid();
        var offerB = Guid.NewGuid();
        await tracker.RecordScoreAsync("offers", offerA, 1.0, ct);
        await tracker.RecordScoreAsync("offers", offerB, 4.0, ct);
        var top = await tracker.GetTopAsync("offers", 5, ct);
        top[0].Id.Should().Be(offerB);
        top[0].Rank.Should().Be(1);

        var pipelines = RabbitMqTopology.GetPipelines(new MessagingOptions());
        pipelines.Select(p => p.Key).Should().BeEquivalentTo(
            ["notifications", "audit", "expiry", "vouchers", "reminders"]);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "DMGoTravel.Tests";
        public string ContentRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "dmgo-spec016-tests");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
