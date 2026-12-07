namespace DMGoTravel.Application.Common.Interfaces;

public sealed record DependencyHealthStatus(string Status);

public sealed record ProviderHealthStatus(string Provider, string Status);

public sealed record InfrastructureDependenciesHealth(
    DependencyHealthStatus Postgres,
    ProviderHealthStatus Cache,
    ProviderHealthStatus Messaging);

public sealed record InfrastructureHealthSnapshot(
    string OverallStatus,
    bool IsPostgresHealthy,
    InfrastructureDependenciesHealth Dependencies);

/// <summary>
/// Puerto ligero de diagnóstico operativo para PostgreSQL, caché distribuida y mensajería asíncrona (FR-014).
/// </summary>
public interface IInfrastructureHealthProbe
{
    Task<InfrastructureHealthSnapshot> ProbeAsync(CancellationToken cancellationToken = default);
}
