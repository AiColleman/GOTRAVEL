namespace DMGoTravel.Infrastructure.Messaging;

/// <summary>
/// Señal ligera en memoria para despertar inmediatamente al OutboxRelayWorker tras un commit en PostgreSQL,
/// reduciendo la latencia de despacho de segundos a milisegundos sin sacrificar el patrón Transactional Outbox.
/// </summary>
public sealed class OutboxWakeupSignal : IDisposable
{
    private readonly SemaphoreSlim _signal = new(0, 1);
    private bool _disposed;

    public void Notify()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (_signal.CurrentCount == 0)
            {
                _signal.Release();
            }
        }
        catch (SemaphoreFullException)
        {
            // Ya existe una señal pendiente de consumo.
        }
        catch (ObjectDisposedException)
        {
            // Apagado en curso.
        }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        await _signal.WaitAsync(timeout, cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _signal.Dispose();
    }
}
