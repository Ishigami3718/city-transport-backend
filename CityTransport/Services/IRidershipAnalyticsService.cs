using CityTransport.DTOs.Ridership;

namespace CityTransport.Services;

public interface IRidershipAnalyticsService
{
    Task<OccupancyResponseDto> GetRouteOccupancyAsync(OccupancyRequestDto request);

    Task<RidershipResponseDto> GetRouteRidershipAsync(RidershipRequestDto request);
}