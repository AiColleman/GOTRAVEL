using DMGoTravel.Application.Common.Interfaces;
using MediatR;

namespace DMGoTravel.Application.Features.Catalog.GetTrendingCatalog;

public sealed record GetTrendingCatalogQuery(int Limit = 6) : IRequest<TrendingCatalogDto>;

public sealed class GetTrendingCatalogQueryHandler
    : IRequestHandler<GetTrendingCatalogQuery, TrendingCatalogDto>
{
    private readonly ITrendingTracker _trending;
    private readonly IDateTimeProvider _clock;

    public GetTrendingCatalogQueryHandler(ITrendingTracker trending, IDateTimeProvider clock)
    {
        _trending = trending;
        _clock = clock;
    }

    public async Task<TrendingCatalogDto> Handle(
        GetTrendingCatalogQuery request,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit, 1, 24);
        var offers = await _trending.GetTopAsync("offers", limit, cancellationToken);
        var hotels = await _trending.GetTopAsync("hotels", limit, cancellationToken);

        return new TrendingCatalogDto(
            Offers: offers,
            Hotels: hotels,
            ObservedAtUtc: _clock.UtcNow);
    }
}
