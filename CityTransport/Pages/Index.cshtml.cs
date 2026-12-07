using CityTransport.DTOs.Analytics;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CityTransport.Pages
{
    public class IndexModel : PageModel
    {
        private readonly IFinancialAnalyticsService _analyticsService;
        private readonly ILogger<IndexModel> _logger;

        public IndexModel(IFinancialAnalyticsService analyticsService, ILogger<IndexModel> logger)
        {
            _analyticsService = analyticsService;
            _logger = logger;
        }

        public RevenueReportResponseDto Report { get; private set; } = new();

        public DateTime? FilterFrom { get; set; }

        public DateTime? FilterTo { get; set; }

        public Guid? FilterRouteId { get; set; }

        public PaymentMethod? FilterPaymentMethod { get; set; }

        public string? ErrorMessage { get; set; }

        public async Task OnGetAsync(DateTime? from, DateTime? to, Guid? routeId, PaymentMethod? paymentMethod)
        {
            FilterFrom = from;
            FilterTo = to;
            FilterRouteId = routeId;
            FilterPaymentMethod = paymentMethod;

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
        }
    }
}
