using DMGoTravel.Application.Common.Exceptions;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Features.Hotels.Dtos;
using DMGoTravel.Domain.Modules.Catalog;
using MediatR;

namespace DMGoTravel.Application.Features.Hotels.Public;

public sealed record ListPublicHotelsQuery : IRequest<HotelPublicListDto>;

public sealed class ListPublicHotelsQueryHandler : IRequestHandler<ListPublicHotelsQuery, HotelPublicListDto>
{
    private readonly IHotelRepository _hotels;
    private readonly IDateTimeProvider _clock;
    private readonly IPublicReadCache _cache;

    public ListPublicHotelsQueryHandler(
        IHotelRepository hotels,
        IDateTimeProvider clock,
        IPublicReadCache cache)
    {
        _hotels = hotels;
        _clock = clock;
        _cache = cache;
    }

    public async Task<HotelPublicListDto> Handle(ListPublicHotelsQuery request, CancellationToken cancellationToken)
    {
        var today = _clock.TodayInPeru;
        var keySuffix = $"public:{today:yyyy-MM-dd}";
        var cached = await _cache.GetAsync<HotelPublicListDto>("hotels", keySuffix, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var hotels = await _hotels.ListActiveOrderedAsync(cancellationToken);
        var hotelIds = hotels.Select(h => h.Id).ToList();

        var availableHotels = await _hotels.GetHotelsWithFutureAvailabilityAsync(hotelIds, today, cancellationToken);
        var images = await _hotels.GetImagesForHotelsAsync(hotelIds, cancellationToken);
        var imagesByHotel = images
            .Where(i => i.HotelId.HasValue)
            .GroupBy(i => i.HotelId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var items = hotels
            .Select(h => HotelMapper.ToPublicItemDto(
                h,
                imagesByHotel.TryGetValue(h.Id, out var list) ? list : [],
                availableHotels.Contains(h.Id)))
            .ToList();

        var result = new HotelPublicListDto(items);
        await _cache.SetAsync("hotels", keySuffix, result, cancellationToken: cancellationToken);
        return result;
    }
}

public sealed record GetPublicHotelQuery(Guid Id) : IRequest<HotelPublicDetailDto>;

public sealed class GetPublicHotelQueryHandler : IRequestHandler<GetPublicHotelQuery, HotelPublicDetailDto>
{
    private readonly IHotelRepository _hotels;
    private readonly IDateTimeProvider _clock;
    private readonly ITrendingTracker? _trending;

    public GetPublicHotelQueryHandler(
        IHotelRepository hotels,
        IDateTimeProvider clock,
        ITrendingTracker? trending = null)
    {
        _hotels = hotels;
        _clock = clock;
        _trending = trending;
    }

    public async Task<HotelPublicDetailDto> Handle(GetPublicHotelQuery request, CancellationToken cancellationToken)
    {
        var hotel = await _hotels.GetActiveByPublicIdAsync(request.Id, cancellationToken);
        if (hotel is null)
        {
            throw new NotFoundAppException("Hotel no disponible.");
        }

        if (_trending is not null)
        {
            await _trending.RecordScoreAsync("hotels", hotel.PublicId, 1.0, cancellationToken);
        }

        var today = _clock.TodayInPeru;
        var availableHotels = await _hotels.GetHotelsWithFutureAvailabilityAsync([hotel.Id], today, cancellationToken);
        var hotelImages = await _hotels.GetImagesForHotelsAsync([hotel.Id], cancellationToken);
        var roomTypeIds = hotel.RoomTypes.Select(r => r.Id).ToList();
        var roomImagesList = await _hotels.GetImagesForRoomTypesAsync(roomTypeIds, cancellationToken);
        var roomImages = roomImagesList
            .Where(i => i.RoomTypeId.HasValue)
            .GroupBy(i => i.RoomTypeId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        return HotelMapper.ToPublicDetailDto(hotel, hotelImages, roomImages, availableHotels.Contains(hotel.Id));
    }
}

public sealed record ListLodgingByDepartureQuery(Guid DepartureId) : IRequest<LodgingProposalListDto>;

public sealed class ListLodgingByDepartureQueryHandler
    : IRequestHandler<ListLodgingByDepartureQuery, LodgingProposalListDto>
{
    private readonly IOfferRepository _offers;
    private readonly IHotelRepository _hotels;

    public ListLodgingByDepartureQueryHandler(IOfferRepository offers, IHotelRepository hotels)
    {
        _offers = offers;
        _hotels = hotels;
    }

    public async Task<LodgingProposalListDto> Handle(
        ListLodgingByDepartureQuery request,
        CancellationToken cancellationToken)
    {
        var departure = await _offers.GetDepartureByPublicIdAsync(request.DepartureId, cancellationToken);
        if (departure is null || !departure.IsActive)
        {
            throw new NotFoundAppException("La salida no existe o no está disponible.");
        }

        var proposals = await _hotels.ListActiveProposalsByDepartureIdAsync(departure.Id, cancellationToken);
        if (proposals.Count == 0)
        {
            return new LodgingProposalListDto([]);
        }

        var hotelIds = proposals.Select(p => p.HotelId).Distinct().ToList();
        var activeHotels = await _hotels.GetActiveByIdsAsync(hotelIds, cancellationToken);
        var hotelsById = activeHotels.ToDictionary(h => h.Id);

        var allRoomTypeIds = activeHotels
            .SelectMany(h => h.RoomTypes)
            .Where(r => r.IsActive && r.DeletedAtUtc is null)
            .Select(r => r.Id)
            .Distinct()
            .ToList();

        var allRoomImages = await _hotels.GetImagesForRoomTypesAsync(allRoomTypeIds, cancellationToken);
        var roomImagesByRoomType = allRoomImages
            .Where(i => i.RoomTypeId.HasValue)
            .GroupBy(i => i.RoomTypeId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var items = new List<LodgingProposalDto>(proposals.Count);
        foreach (var proposal in proposals)
        {
            if (!hotelsById.TryGetValue(proposal.HotelId, out var hotel))
            {
                continue;
            }

            var hasActiveRoomTypes = hotel.RoomTypes.Any(r => r.IsActive && r.DeletedAtUtc is null);
            if (!hasActiveRoomTypes)
            {
                continue;
            }

            items.Add(HotelMapper.ToProposalDto(proposal, hotel, departure.PublicId, roomImagesByRoomType));
        }

        return new LodgingProposalListDto(items);
    }
}
