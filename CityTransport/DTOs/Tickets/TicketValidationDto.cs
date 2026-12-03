namespace CityTransport.DTOs.Tickets;

public class TicketValidationDto
{
    public Guid Id { get; set; }
    public Guid? TicketId { get; set; }
    public Guid InspectorId { get; set; }
    public Guid? RouteId { get; set; }
    public string? RouteNumber { get; set; }
    public string? RouteName { get; set; }
    public Guid? ShiftId { get; set; }
    public DateTime ScannedAt { get; set; }
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
}
