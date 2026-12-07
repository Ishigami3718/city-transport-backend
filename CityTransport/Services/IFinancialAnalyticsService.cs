using CityTransport.DTOs.Analytics;

namespace CityTransport.Services;

public interface IFinancialAnalyticsService
{
    Task<RevenueReportResponseDto> GetRevenueReportAsync(RevenueReportRequestDto request);
}