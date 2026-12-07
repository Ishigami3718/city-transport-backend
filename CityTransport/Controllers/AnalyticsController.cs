using CityTransport.DTOs.Analytics;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CityTransport.Controllers;

[ApiController]
[Route("api/v1/analytics/revenue")]
[Authorize(Roles = UserRoles.AdminOnly)]
public class AnalyticsController : ControllerBase
{
    private readonly IFinancialAnalyticsService _analyticsService;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(IFinancialAnalyticsService analyticsService, ILogger<AnalyticsController> logger)
    {
        _analyticsService = analyticsService;
        _logger = logger;
    }

    /// <summary>
    /// Отримати фінансовий звіт про доходи перевізника за період.
    /// Доступно для ролей: Admin, Carrier.
    /// </summary>
    [HttpGet]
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
}