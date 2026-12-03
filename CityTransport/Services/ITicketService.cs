using CityTransport.DTOs.Tickets;

namespace CityTransport.Services;

public interface ITicketService
{
    Task<IEnumerable<TicketDto>> GetUserTicketsAsync(Guid userId, bool onlyActive = false);
    Task<TicketDto?> GetTicketByIdAsync(Guid ticketId, Guid userId);

    
    Task<IEnumerable<string>> GetAvailableTicketTypesAsync();
    Task<TicketVerificationResultDto> VerifyAndUseTicketAsync(
        string encryptedPayload,
        Guid? inspectorId = null,
        Guid? routeId = null,
        Guid? shiftId = null);
    Task<IEnumerable<TicketValidationDto>> GetInspectorScansAsync(
        Guid inspectorId,
        DateTime? from = null,
        DateTime? to = null,
        Guid? shiftId = null);
}