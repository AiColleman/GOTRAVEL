using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Features.Reservations.ExpireReservations;
using DMGoTravel.Infrastructure.Messaging;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Services;

/// <summary>
/// Trabajo en segundo plano para vencimiento automático de reservas pendientes
/// (Spec 003 / HU-20). En modo RabbitMq dispara el evento hacia dmgo.reservations.expiry
/// (con fallback directo si el broker está temporalmente caído para preservar SLA ≤60 s DEC-034).
/// </summary>
public sealed class ReservationExpiryWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<MessagingOptions> _messagingOptions;
    private readonly ILogger<ReservationExpiryWorker> _logger;
    private readonly TimeSpan _interval;

    public ReservationExpiryWorker(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        IOptions<MessagingOptions> messagingOptions,
        ILogger<ReservationExpiryWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _messagingOptions = messagingOptions;
        _logger = logger;

        var seconds = configuration.GetValue("OperationalParameters:ReservationExpiryIntervalSeconds", 30);
        _interval = TimeSpan.FromSeconds(Math.Clamp(seconds, 5, 60));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunCycleAsync(stoppingToken);
        }
    }

    private async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();

            if (_messagingOptions.Value.IsRabbitMqEnabled)
            {
                var publisher = scope.ServiceProvider.GetRequiredService<IMessageBusPublisher>();
                var clock = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();
                try
                {
                    await publisher.PublishAsync(
                        routingKey: RabbitMqTopology.ReservationExpiryRoutingKey,
                        eventType: RabbitMqTopology.ReservationExpiryEventType,
                        payload: new ReservationExpiryCheckPayload(clock.UtcNow),
                        correlationId: $"expiry-{Guid.NewGuid():N}",
                        cancellationToken: cancellationToken);
                    return;
                }
                catch (Exception brokerEx)
                {
                    _logger.LogWarning(
                        brokerEx,
                        "No se pudo publicar disparo de vencimiento en RabbitMQ; ejecutando respaldo InProcess para respetar SLA DEC-034.");
                }
            }

            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new ProcessExpiredReservationsCommand(), cancellationToken);

            if (result.Cancelled > 0 || result.Failed > 0)
            {
                _logger.LogInformation(
                    "Ciclo de vencimiento completado: inspeccionadas={Inspected}, canceladas={Cancelled}, omitidas={Skipped}, fallidas={Failed}.",
                    result.Inspected,
                    result.Cancelled,
                    result.Skipped,
                    result.Failed);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado durante el ciclo de vencimiento automático de reservas.");
        }
    }
}
