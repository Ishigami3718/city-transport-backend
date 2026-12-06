using CityTransport.DTOs.Shifts;

namespace CityTransport.Services;

public interface IShiftService
{
    Task<ShiftDto> StartShiftAsync(Guid userId, StartShiftRequestDto dto);
    Task<ShiftDto?> EndShiftAsync(Guid userId);
    Task<ShiftDto?> GetCurrentShiftAsync(Guid userId);
}
