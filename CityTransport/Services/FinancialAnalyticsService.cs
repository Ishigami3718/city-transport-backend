using CityTransport.Data;
using CityTransport.DTOs.Analytics;
using CityTransport.Entities;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Services;

public class FinancialAnalyticsService : IFinancialAnalyticsService
{
    private readonly AppDbContext _context;

    public FinancialAnalyticsService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<RevenueReportResponseDto> GetRevenueReportAsync(RevenueReportRequestDto request)
    {
        var from = request.From ?? DateTime.UtcNow.AddDays(-30);
        var to = (request.To ?? DateTime.UtcNow).Date.AddDays(1).AddTicks(-1); // include the whole day

        // Base query: only paid orders within the date range
        var query = _context.Orders
            .Include(o => o.Route)
            .Include(o => o.Tariff)
            .Where(o => o.Status == OrderStatus.Paid)
            .Where(o => o.CreatedAt >= from && o.CreatedAt <= to);

        if (request.RouteId.HasValue)
        {
            query = query.Where(o => o.RouteId == request.RouteId.Value);
        }

        if (request.PaymentMethod.HasValue)
        {
            query = query.Where(o => o.PaymentMethod == request.PaymentMethod.Value);
        }

        var orders = await query.ToListAsync();

        // --- Summary ---
        var totalRevenue = orders.Sum(o => o.TotalAmount);
        var ticketsSold = orders.Sum(o => o.Quantity);
        var ordersCount = orders.Count;
        var averageCheck = ordersCount > 0 ? totalRevenue / ordersCount : 0m;

        // --- Daily revenue ---
        var dailyRevenue = orders
            .GroupBy(o => o.CreatedAt.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailyRevenueDto
            {
                Date = g.Key.ToString("yyyy-MM-dd"),
                Revenue = g.Sum(o => o.TotalAmount),
                TicketsSold = g.Sum(o => o.Quantity)
            })
            .ToList();

        // --- Payment method breakdown ---
        var paymentMethodBreakdown = orders
            .GroupBy(o => o.PaymentMethod)
            .Select(g => new PaymentMethodRevenueDto
            {
                PaymentMethod = g.Key.ToString(),
                Revenue = g.Sum(o => o.TotalAmount),
                TicketsSold = g.Sum(o => o.Quantity),
                OrdersCount = g.Count()
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        // --- Route breakdown ---
        var routeBreakdown = orders
            .GroupBy(o => o.RouteId)
            .Select(g => new RouteRevenueDto
            {
                RouteId = g.Key,
                RouteNumber = g.FirstOrDefault()?.Route?.Number ?? string.Empty,
                RouteName = g.FirstOrDefault()?.Route?.Name ?? "Без маршруту",
                Revenue = g.Sum(o => o.TotalAmount),
                TicketsSold = g.Sum(o => o.Quantity),
                OrdersCount = g.Count()
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        // --- Tariff breakdown ---
        var tariffBreakdown = orders
            .GroupBy(o => o.TariffId)
            .Select(g => new TariffRevenueDto
            {
                TariffId = g.Key,
                TariffName = g.FirstOrDefault()?.Tariff?.Name ?? string.Empty,
                Price = g.FirstOrDefault()?.Tariff?.Price ?? 0m,
                Revenue = g.Sum(o => o.TotalAmount),
                TicketsSold = g.Sum(o => o.Quantity),
                OrdersCount = g.Count()
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        return new RevenueReportResponseDto
        {
            Summary = new RevenueSummaryDto
            {
                TotalRevenue = totalRevenue,
                TicketsSold = ticketsSold,
                OrdersCount = ordersCount,
                AverageCheck = averageCheck,
                PeriodFrom = from,
                PeriodTo = to
            },
            DailyRevenue = dailyRevenue,
            PaymentMethodBreakdown = paymentMethodBreakdown,
            RouteBreakdown = routeBreakdown,
            TariffBreakdown = tariffBreakdown
        };
    }
}