namespace CityTransport.DTOs.Tickets;

public class VerifyTicketRequestDto
{
    public string EncryptedPayload { get; set; } = string.Empty;
    public Guid? RouteId { get; set; }
    public Guid? ShiftId { get; set; }
}