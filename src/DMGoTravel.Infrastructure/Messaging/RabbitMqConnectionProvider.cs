using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace DMGoTravel.Infrastructure.Messaging;

public sealed class RabbitMqConnectionProvider : IAsyncDisposable, IDisposable
{
    private readonly MessagingOptions _options;
    private readonly ILogger<RabbitMqConnectionProvider> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private bool _topologyDeclared;
    private bool _disposed;

    public RabbitMqConnectionProvider(
        IOptions<MessagingOptions> options,
        ILogger<RabbitMqConnectionProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IConnection?> TryGetOpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || !_options.IsRabbitMqEnabled || string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return null;
        }

        if (_connection is { IsOpen: true } && _topologyDeclared)
        {
            return _connection;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_disposed)
            {
                return null;
            }

            if (_connection is { IsOpen: true } && _topologyDeclared)
            {
                return _connection;
            }

            if (_connection is not null)
            {
                try
                {
                    await _connection.CloseAsync(cancellationToken);
                    _connection.Dispose();
                }
                catch
                {
                    // Ignorar cierre de conexión previa caída antes de reconectar
                }

                _connection = null;
                _topologyDeclared = false;
            }

            var factory = new ConnectionFactory
            {
                Uri = new Uri(_options.ConnectionString),
                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
                RequestedConnectionTimeout = TimeSpan.FromSeconds(3),
                ClientProvidedName = "dmgotravel-monolith"
            };

            _connection = await factory.CreateConnectionAsync(cancellationToken);

            await using var setupChannel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
            await RabbitMqTopology.EnsureDeclaredAsync(setupChannel, _options, cancellationToken);
            _topologyDeclared = true;

            _logger.LogInformation(
                "Conexión AMQP con RabbitMQ establecida y topología durable asegurada (exchange={Exchange}).",
                _options.ExchangeName);

            return _connection;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                ex,
                "No se pudo conectar a RabbitMQ. Los eventos permanecerán seguros en el Outbox de PostgreSQL hasta reconectar.");
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || !_options.IsRabbitMqEnabled || string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return false;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            var conn = await TryGetOpenConnectionAsync(cts.Token);
            return conn is { IsOpen: true };
        }
        catch
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_connection is not null)
        {
            try
            {
                await _connection.CloseAsync();
            }
            catch
            {
                // Ignorar error durante apagado
            }

            _connection.Dispose();
        }

        _gate.Dispose();
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
