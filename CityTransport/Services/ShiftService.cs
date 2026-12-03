using CityTransport.Data;
using CityTransport.DTOs.Shifts;
using CityTransport.Entities;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Services;

public class ShiftService : IShiftService
{
    private readonly AppDbContext _dbContext;

    public ShiftService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ShiftDto> StartShiftAsync(Guid userId, StartShiftRequestDto dto)
    {
        var route = await _dbContext.Routes.FindAsync(dto.RouteId)
            ?? throw new KeyNotFoundException($"Маршрут з ID '{dto.RouteId}' не знайдено.");

        var activeShifts = await _dbContext.Shifts
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var existing in activeShifts)
        {
            existing.IsActive = false;
            existing.EndedAt = now;
        }

        var shift = new Shift
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RouteId = route.Id,
            Route = route,
            VehicleNumber = dto.VehicleNumber.Trim(),
            StartedAt = now,
            IsActive = true
        };

        _dbContext.Shifts.Add(shift);
        await _dbContext.SaveChangesAsync();

        return MapToDto(shift);
    }

    public async Task<ShiftDto?> EndShiftAsync(Guid userId)
    {
        var activeShift = await _dbContext.Shifts
            .Include(s => s.Route)
            .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

        if (activeShift == null)
        {
            return null;
        }

        activeShift.IsActive = false;
        activeShift.EndedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        return MapToDto(activeShift);
    }

    public async Task<ShiftDto?> GetCurrentShiftAsync(Guid userId)
    {
        var activeShift = await _dbContext.Shifts
            .Include(s => s.Route)
            .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

        return activeShift == null ? null : MapToDto(activeShift);
    }

    private static ShiftDto MapToDto(Shift shift) => new()
    {
        Id = shift.Id,
        UserId = shift.UserId,
        RouteId = shift.RouteId,
        RouteNumber = shift.Route?.Number ?? string.Empty,
        RouteName = shift.Route?.Name ?? string.Empty,
        VehicleNumber = shift.VehicleNumber,
        StartedAt = shift.StartedAt,
        EndedAt = shift.EndedAt,
        IsActive = shift.IsActive
    };
}
