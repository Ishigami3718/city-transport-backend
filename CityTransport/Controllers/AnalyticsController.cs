using CityTransport.DTOs.Analytics;
using CityTransport.DTOs.Ridership;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CityTransport.Controllers;

[ApiController]
[Route("api/v1/analytics")]
[Authorize(Roles = UserRoles.AdminOnly)]
public class AnalyticsController : ControllerBase
{
    private readonly IFinancialAnalyticsService _analyticsService;
    private readonly IRidershipAnalyticsService _ridershipService;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(IFinancialAnalyticsService analyticsService, IRidershipAnalyticsService ridershipService, ILogger<AnalyticsController> logger)
    {
        _analyticsService = analyticsService;
        _ridershipService = ridershipService;
        _logger = logger;
    }

    /// <summary>
    /// Отримати фінансовий звіт про доходи перевізника за період.
    /// Доступно для ролей: Admin, Carrier.
    /// </summary>
    [HttpGet("revenue")]
    [ProducesResponseType(typeof(RevenueReportResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRevenueReport(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] Guid? routeId,
        [FromQuery] PaymentMethod? paymentMethod)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            return BadRequest(new { message = "Параметр 'from' не може бути пізнішим за 'to'." });
        }

        var request = new RevenueReportRequestDto
        {
            From = from,
            To = to,
            RouteId = routeId,
            PaymentMethod = paymentMethod
        };

        try
        {
            var report = await _analyticsService.GetRevenueReportAsync(request);
            return Ok(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating revenue report.");
            return StatusCode(500, "Internal server error");
        }
    }

    /// <summary>
    /// Отримати звіт про завантаженість маршрутів у вказаний час.
    /// Доступно для ролей: Admin, Carrier.
    /// </summary>
    [HttpGet("occupancy")]
    [ProducesResponseType(typeof(OccupancyResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRouteOccupancy(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] Guid? routeId,
        [FromQuery] int? dayOfWeek,
        [FromQuery] int? hourFrom,
        [FromQuery] int? hourTo)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            return BadRequest(new { message = "Параметр 'from' не може бути пізнішим за 'to'." });
        }

        if (dayOfWeek.HasValue && (dayOfWeek < 0 || dayOfWeek > 6))
        {
            return BadRequest(new { message = "Параметр 'dayOfWeek' має бути від 0 (Неділя) до 6 (Субота)." });
        }

        if (hourFrom.HasValue && (hourFrom < 0 || hourFrom > 23))
        {
            return BadRequest(new { message = "Параметр 'hourFrom' має бути від 0 до 23." });
        }

        if (hourTo.HasValue && (hourTo < 0 || hourTo > 23))
        {
            return BadRequest(new { message = "Параметр 'hourTo' має бути від 0 до 23." });
        }

        if (hourFrom.HasValue && hourTo.HasValue && hourFrom > hourTo)
        {
            return BadRequest(new { message = "Параметр 'hourFrom' не може бути пізнішим за 'hourTo'." });
        }

        var request = new OccupancyRequestDto
        {
            From = from,
            To = to,
            RouteId = routeId,
            DayOfWeek = dayOfWeek,
            HourFrom = hourFrom,
            HourTo = hourTo
        };

        try
        {
            var report = await _ridershipService.GetRouteOccupancyAsync(request);
            return Ok(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating occupancy report.");
            return StatusCode(500, "Internal server error");
        }
    }

    /// <summary>
    /// Отримати статистику пасажиропотоку по маршрутах.
    /// Доступно для ролей: Admin, Carrier.
    /// </summary>
    [HttpGet("ridership")]
    [ProducesResponseType(typeof(RidershipResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRouteRidership(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] Guid? routeId)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            return BadRequest(new { message = "Параметр 'from' не може бути пізнішим за 'to'." });
        }

        var request = new RidershipRequestDto
        {
            From = from,
            To = to,
            RouteId = routeId
        };

        try
        {
            var report = await _ridershipService.GetRouteRidershipAsync(request);
            return Ok(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating ridership report.");
            return StatusCode(500, "Internal server error");
        }
    }
}