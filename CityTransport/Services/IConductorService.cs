using CityTransport.DTOs.Conductor;

namespace CityTransport.Services;

public interface IConductorService
{
    Task<SellTicketResponseDto> SellTicketAsync(Guid inspectorId, SellTicketRequestDto request);
}
