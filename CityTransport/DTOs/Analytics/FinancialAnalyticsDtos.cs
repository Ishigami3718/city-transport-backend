using CityTransport.Entities;

namespace CityTransport.DTOs.Analytics;

public class RevenueReportRequestDto
{
    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    public Guid? RouteId { get; set; }

    public PaymentMethod? PaymentMethod { get; set; }
}

public class RevenueReportResponseDto
{
    public RevenueSummaryDto Summary { get; set; } = new();

    public List<DailyRevenueDto> DailyRevenue { get; set; } = new();

    public List<PaymentMethodRevenueDto> PaymentMethodBreakdown { get; set; } = new();

    public List<RouteRevenueDto> RouteBreakdown { get; set; } = new();

    public List<TariffRevenueDto> TariffBreakdown { get; set; } = new();
}

public class RevenueSummaryDto
{
    public decimal TotalRevenue { get; set; }

    public int TicketsSold { get; set; }

    public int OrdersCount { get; set; }

    public decimal AverageCheck { get; set; }

    public DateTime PeriodFrom { get; set; }

    public DateTime PeriodTo { get; set; }
}

public class DailyRevenueDto
{
    public string Date { get; set; } = string.Empty;

    public decimal Revenue { get; set; }

    public int TicketsSold { get; set; }
}

public class PaymentMethodRevenueDto
{
    public string PaymentMethod { get; set; } = string.Empty;

    public decimal Revenue { get; set; }

    public int TicketsSold { get; set; }

    public int OrdersCount { get; set; }
}

public class RouteRevenueDto
{
    public Guid? RouteId { get; set; }

    public string RouteNumber { get; set; } = string.Empty;

    public string RouteName { get; set; } = string.Empty;

    public decimal Revenue { get; set; }

    public int TicketsSold { get; set; }

    public int OrdersCount { get; set; }
}

public class TariffRevenueDto
{
    public Guid TariffId { get; set; }

    public string TariffName { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public decimal Revenue { get; set; }

    public int TicketsSold { get; set; }

    public int OrdersCount { get; set; }
}