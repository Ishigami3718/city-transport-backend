namespace CityTransport.Entities;

public class TicketValidation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? TicketId { get; set; }
    public Ticket? Ticket { get; set; }

    public Guid InspectorId { get; set; }
    public User Inspector { get; set; } = null!;

    public Guid? RouteId { get; set; }
    public Route? Route { get; set; }

    public Guid? ShiftId { get; set; }
    public Shift? Shift { get; set; }

    public DateTime ScannedAt { get; set; } = DateTime.UtcNow;
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
}
