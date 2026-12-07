using DMGoTravel.Application.Common.Interfaces;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class NoOpMessageBusPublisher : IMessageBusPublisher
{
    public bool IsAsynchronousBrokerEnabled => false;

    public void SignalOutboxPendingWork()
    {
    }

    public Task PublishAsync<TPayload>(
        string routingKey,
        string eventType,
        TPayload payload,
        string? correlationId = null,
        CancellationToken cancellationToken = default) => Task.CompletedTask;
}
