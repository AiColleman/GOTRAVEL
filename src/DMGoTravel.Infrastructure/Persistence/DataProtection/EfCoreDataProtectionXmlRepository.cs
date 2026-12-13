using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DMGoTravel.Infrastructure.Persistence.DataProtection;

/// <summary>
/// Repositorio XML de Data Protection respaldado por PostgreSQL (tabla data_protection_key).
/// Sustituye a PersistKeysToFileSystem para mantener el contenedor Docker stateless en AWS EC2 (ADR-020).
/// </summary>
public sealed class EfCoreDataProtectionXmlRepository : IXmlRepository
{
    private readonly IServiceScopeFactory _scopeFactory;

    public EfCoreDataProtectionXmlRepository(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return db.DataProtectionKeys
            .AsNoTracking()
            .OrderBy(key => key.Id)
            .Select(key => key.Xml)
            .ToList()
            .Select(xml => XElement.Parse(xml))
            .ToList()
            .AsReadOnly();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        db.DataProtectionKeys.Add(new DataProtectionKeyRecord
        {
            FriendlyName = friendlyName ?? string.Empty,
            Xml = element.ToString(SaveOptions.DisableFormatting),
            CreatedAtUtc = DateTime.UtcNow
        });

        db.SaveChanges();
    }
}
