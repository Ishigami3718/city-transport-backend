using System.ComponentModel.DataAnnotations;

namespace CityTransport.DTOs.Shifts;

public class StartShiftRequestDto
{
    [Required]
    public Guid RouteId { get; set; }

    [Required]
    [MaxLength(50)]
    public string VehicleNumber { get; set; } = string.Empty;
}

public class ShiftDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid RouteId { get; set; }
    public string RouteNumber { get; set; } = string.Empty;
    public string RouteName { get; set; } = string.Empty;
    public string VehicleNumber { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public bool IsActive { get; set; }
}
