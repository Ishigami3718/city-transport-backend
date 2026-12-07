using CityTransport.DTOs.Analytics;
using CityTransport.DTOs.Ridership;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CityTransport.Pages
{
    public class IndexModel : PageModel
    {
        private readonly IFinancialAnalyticsService _analyticsService;
        private readonly IRidershipAnalyticsService _ridershipService;
        private readonly ILogger<IndexModel> _logger;

        public IndexModel(IFinancialAnalyticsService analyticsService, IRidershipAnalyticsService ridershipService, ILogger<IndexModel> logger)
        {
            _analyticsService = analyticsService;
            _ridershipService = ridershipService;
            _logger = logger;
        }

        public RevenueReportResponseDto Report { get; private set; } = new();

        public OccupancyResponseDto OccupancyReport { get; private set; } = new();

        public RidershipResponseDto RidershipReport { get; private set; } = new();

        public DateTime? FilterFrom { get; set; }

        public DateTime? FilterTo { get; set; }

        public Guid? FilterRouteId { get; set; }

        public PaymentMethod? FilterPaymentMethod { get; set; }

        public int? FilterHourFrom { get; set; }

        public int? FilterHourTo { get; set; }

        public int? FilterDayOfWeek { get; set; }

        public string? ErrorMessage { get; set; }

        public async Task OnGetAsync(DateTime? from, DateTime? to, Guid? routeId, PaymentMethod? paymentMethod, int? hourFrom, int? hourTo, int? dayOfWeek)
        {
            FilterFrom = from;
            FilterTo = to;
            FilterRouteId = routeId;
            FilterPaymentMethod = paymentMethod;
            FilterHourFrom = hourFrom;
            FilterHourTo = hourTo;
            FilterDayOfWeek = dayOfWeek;

            try
            {
                Report = await _analyticsService.GetRevenueReportAsync(new RevenueReportRequestDto
                {
                    From = from,
                    To = to,
                    RouteId = routeId,
                    PaymentMethod = paymentMethod
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load revenue report for dashboard.");
                ErrorMessage = "Не вдалося завантажити звіт про доходи. Спробуйте пізніше.";
            }

            try
            {
                OccupancyReport = await _ridershipService.GetRouteOccupancyAsync(new OccupancyRequestDto
                {
                    From = from,
                    To = to,
                    RouteId = routeId,
                    DayOfWeek = dayOfWeek,
                    HourFrom = hourFrom,
                    HourTo = hourTo
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load occupancy report for dashboard.");
            }

            try
            {
                RidershipReport = await _ridershipService.GetRouteRidershipAsync(new RidershipRequestDto
                {
                    From = from,
                    To = to,
                    RouteId = routeId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load ridership report for dashboard.");
            }
        }
    }
}
