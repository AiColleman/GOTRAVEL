namespace DMGoTravel.Infrastructure.Persistence.Caching;

public sealed class RedisCacheOptions
{
    public const string CachingSectionName = "Caching";
    public const string RedisSectionName = "Redis";

    public string Provider { get; set; } = "Memory";
    public bool Enabled { get; set; } = true;
    public int TtlSeconds { get; set; } = 30;
    public string ConnectionString { get; set; } = string.Empty;
    public string InstancePrefix { get; set; } = "dmgo:v1:";
    public int OperationTimeoutMs { get; set; } = 200;

    public string NormalizedPrefix =>
        string.IsNullOrWhiteSpace(InstancePrefix)
            ? "dmgo:v1:"
            : InstancePrefix.EndsWith(':') ? InstancePrefix : $"{InstancePrefix}:";
}
