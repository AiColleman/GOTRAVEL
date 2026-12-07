namespace DMGoTravel.Application.Common.Interfaces;

/// <summary>
/// Puerto asíncrono de caché de lectura para proyecciones DTO públicas descriptivas (ADR-019 / RP06).
/// Prohibido almacenar disponibilidad de cupos, inventario hotelero, reservas, pagos o secretos.
/// </summary>
public interface IPublicReadCache
{
    Task<T?> GetAsync<T>(string scope, string keySuffix, CancellationToken cancellationToken = default)
        where T : class;

    Task SetAsync<T>(string scope, string keySuffix, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
        where T : class;
}
