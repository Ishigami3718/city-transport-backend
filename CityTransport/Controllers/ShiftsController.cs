using System.Security.Claims;
using CityTransport.DTOs.Shifts;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CityTransport.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Roles = UserRoles.ControllerOrAdmin)]
public class ShiftsController : ControllerBase
{
    private readonly IShiftService _shiftService;

    public ShiftsController(IShiftService shiftService)
    {
        _shiftService = shiftService;
    }

    private Guid? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdClaim, out var userId) ? userId : null;
    }

    /// <summary>
    /// Відкриття нової робочої зміни кондуктора/водія на обраному маршруті
    /// </summary>
    [HttpPost("start")]
    [ProducesResponseType(typeof(ShiftDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StartShift([FromBody] StartShiftRequestDto request)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized(new { message = "User ID not found in session token." });
        }

        try
        {
            var shift = await _shiftService.StartShiftAsync(userId.Value, request);
            return Ok(shift);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Завершення поточної активної зміни кондуктора/водія
    /// </summary>
    [HttpPost("end")]
    [ProducesResponseType(typeof(ShiftDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EndShift()
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized(new { message = "User ID not found in session token." });
        }

        var shift = await _shiftService.EndShiftAsync(userId.Value);
        if (shift == null)
        {
            return NotFound(new { message = "Активну зміну не знайдено." });
        }

        return Ok(shift);
    }

    /// <summary>
    /// Отримання поточної активної зміни кондуктора/водія
    /// </summary>
    [HttpGet("current")]
    [ProducesResponseType(typeof(ShiftDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentShift()
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized(new { message = "User ID not found in session token." });
        }

        var shift = await _shiftService.GetCurrentShiftAsync(userId.Value);
        if (shift == null)
        {
            return NotFound(new { message = "Активну зміну не знайдено." });
        }

        return Ok(shift);
    }
}
