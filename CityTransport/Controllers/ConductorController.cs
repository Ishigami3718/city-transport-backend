using System.Security.Claims;
using CityTransport.DTOs.Conductor;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CityTransport.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Roles = UserRoles.ControllerOrAdmin)]
public class ConductorController : ControllerBase
{
    private readonly IConductorService _conductorService;

    public ConductorController(IConductorService conductorService)
    {
        _conductorService = conductorService;
    }

    /// <summary>
    /// Оформлення та оплата бортового (гостьового) квитка кондуктором/водієм без акаунта пасажира
    /// </summary>
    [HttpPost("sell-ticket")]
    [ProducesResponseType(typeof(SellTicketResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SellTicket([FromBody] SellTicketRequestDto request)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(userIdClaim, out var inspectorId))
        {
            return Unauthorized(new { message = "User ID not found in session token." });
        }

        try
        {
            var result = await _conductorService.SellTicketAsync(inspectorId, request);
            return CreatedAtAction(nameof(SellTicket), new { id = result.TicketId }, result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
