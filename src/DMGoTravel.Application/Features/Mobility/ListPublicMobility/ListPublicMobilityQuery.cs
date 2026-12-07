using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Features.Mobility.Dtos;
using MediatR;

namespace DMGoTravel.Application.Features.Mobility.ListPublicMobility;

public sealed record ListPublicMobilityQuery : IRequest<MobilityPublicListDto>;

public sealed class ListPublicMobilityQueryHandler
    : IRequestHandler<ListPublicMobilityQuery, MobilityPublicListDto>
{
    private readonly IMobilityRepository _mobility;
    private readonly IPublicReadCache _cache;

    public ListPublicMobilityQueryHandler(IMobilityRepository mobility, IPublicReadCache cache)
    {
        _mobility = mobility;
        _cache = cache;
    }

    public async Task<MobilityPublicListDto> Handle(
        ListPublicMobilityQuery request,
        CancellationToken cancellationToken)
    {
        const string keySuffix = "active";
        var cached = await _cache.GetAsync<MobilityPublicListDto>("mobility", keySuffix, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var items = await _mobility.ListActiveOrderedAsync(cancellationToken);
        var result = new MobilityPublicListDto(items.Select(MobilityMapper.ToPublicDto).ToList());
        await _cache.SetAsync("mobility", keySuffix, result, cancellationToken: cancellationToken);
        return result;
    }
}
