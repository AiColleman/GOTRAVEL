using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Features.Catalog;
using DMGoTravel.Application.Features.Reservations.Dtos;
using DMGoTravel.Domain.Modules.Reservations;

namespace DMGoTravel.Application.Features.Reservations;

public sealed class ReservationDtoFactory
{
    private readonly IOfferRepository _offers;

    public ReservationDtoFactory(IOfferRepository offers)
    {
        _offers = offers;
    }

    public async Task<ReservationDto> CreateAsync(Reservation reservation, CancellationToken cancellationToken)
    {
        var departures = await _offers.GetDeparturesByIdsReadOnlyAsync([reservation.DepartureId], cancellationToken);
        var departure = departures.Count > 0 ? departures[0] : null;
        var offers = departure is null
            ? []
            : await _offers.GetByIdsReadOnlyAsync([departure.OfferId], cancellationToken);
        var offer = offers.Count > 0 ? offers[0] : null;

        var departureDto = departure is not null && offer is not null
            ? CatalogMapper.ToDeparture(departure, offer, includeCapacity: true)
            : null;

        return ReservationMapper.ToDto(reservation, departureDto);
    }

    public async Task<IReadOnlyList<ReservationDto>> CreateBatchAsync(
        IReadOnlyList<Reservation> reservations,
        CancellationToken cancellationToken)
    {
        if (reservations.Count == 0)
        {
            return [];
        }

        var departureIds = reservations.Select(r => r.DepartureId).Distinct().ToList();
        var departures = await _offers.GetDeparturesByIdsReadOnlyAsync(departureIds, cancellationToken);
        var departuresById = departures.ToDictionary(d => d.Id);

        var offerIds = departures.Select(d => d.OfferId).Distinct().ToList();
        var offers = await _offers.GetByIdsReadOnlyAsync(offerIds, cancellationToken);
        var offersById = offers.ToDictionary(o => o.Id);

        var result = new List<ReservationDto>(reservations.Count);
        foreach (var reservation in reservations)
        {
            var departureDto = departuresById.TryGetValue(reservation.DepartureId, out var departure) &&
                               offersById.TryGetValue(departure.OfferId, out var offer)
                ? CatalogMapper.ToDeparture(departure, offer, includeCapacity: true)
                : null;

            result.Add(ReservationMapper.ToDto(reservation, departureDto));
        }

        return result;
    }
}
