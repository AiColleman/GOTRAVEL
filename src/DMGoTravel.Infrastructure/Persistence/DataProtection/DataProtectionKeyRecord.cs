namespace DMGoTravel.Infrastructure.Persistence.DataProtection;

/// <summary>
/// Clave XML del anillo de ASP.NET Core Data Protection persistida en PostgreSQL,
/// para que sobreviva a reinicios y redespliegues del contenedor en Render (disco efímero).
/// </summary>
public sealed class DataProtectionKeyRecord
{
    public int Id { get; set; }

    public string FriendlyName { get; set; } = string.Empty;

    public string Xml { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
