namespace DMGoTravel.Application.Common.Interfaces;

public sealed record TrendingEntryDto(
    Guid Id,
    double Score,
    int Rank);

public sealed record TrendingCatalogDto(
    IReadOnlyList<TrendingEntryDto> Offers,
    IReadOnlyList<TrendingEntryDto> Hotels,
    DateTime ObservedAtUtc);

public interface ITrendingTracker
{
    Task RecordScoreAsync(
        string scope,
        Guid publicId,
        double delta = 1.0,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TrendingEntryDto>> GetTopAsync(
        string scope,
        int topN = 6,
        CancellationToken cancellationToken = default);
}
