namespace DMGoTravel.Infrastructure.Persistence.DataProtection;

/// <summary>
/// Clave XML del anillo de ASP.NET Core Data Protection persistida en PostgreSQL,
/// para que sobreviva a reinicios y reemplazos del contenedor Docker en AWS EC2 (ADR-020).
/// </summary>
public sealed class DataProtectionKeyRecord
{
    public int Id { get; set; }

    public string FriendlyName { get; set; } = string.Empty;

    public string Xml { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
