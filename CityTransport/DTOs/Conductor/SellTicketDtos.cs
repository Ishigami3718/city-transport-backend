using System.ComponentModel.DataAnnotations;
using CityTransport.Entities;

namespace CityTransport.DTOs.Conductor;

public class SellTicketRequestDto
{
    [Required]
    public Guid TariffId { get; set; }

    public Guid? RouteId { get; set; }
    public Guid? ShiftId { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    [Range(1, 20)]
    public int Quantity { get; set; } = 1;
}

public class SellTicketResponseDto
{
    public Guid OrderId { get; set; }
    public Guid TicketId { get; set; }
    public string TariffName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public Guid? RouteId { get; set; }
    public string? RouteNumber { get; set; }
    public Guid? ShiftId { get; set; }
    public string QrCodePayload { get; set; } = string.Empty;
    public string QrCodeImageBase64 { get; set; } = string.Empty;
    public DateTime PurchasedAt { get; set; }
    public DateTime ValidUntil { get; set; }
}
