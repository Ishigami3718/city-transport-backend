using System.ComponentModel.DataAnnotations;

namespace CityTransport.DTOs.Ridership;

public class OccupancyRequestDto
{
    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    public Guid? RouteId { get; set; }

    public int? DayOfWeek { get; set; } // 0=Sunday, 1=Monday, ..., 6=Saturday

    public int? HourFrom { get; set; }

    public int? HourTo { get; set; }
}

public class OccupancyResponseDto
{
    public OccupancySummaryDto Summary { get; set; } = new();

    public List<HourlyOccupancyDto> HourlyBreakdown { get; set; } = new();

    public List<RouteOccupancyDto> RouteBreakdown { get; set; } = new();

    public List<DayOfWeekOccupancyDto> DayOfWeekBreakdown { get; set; } = new();
}

public class OccupancySummaryDto
{
    public int TotalBoardings { get; set; }

    public int UniqueRoutes { get; set; }

    public int PeakHour { get; set; }

    public int PeakHourBoardings { get; set; }

    public int PeakDayOfWeek { get; set; }

    public string PeakDayName { get; set; } = string.Empty;

    public double AverageOccupancyPerHour { get; set; }

    public DateTime PeriodFrom { get; set; }

    public DateTime PeriodTo { get; set; }
}

public class HourlyOccupancyDto
{
    public int Hour { get; set; }

    public int DayOfWeek { get; set; }

    public string DayName { get; set; } = string.Empty;

    public Guid? RouteId { get; set; }

    public string RouteNumber { get; set; } = string.Empty;

    public string RouteName { get; set; } = string.Empty;

    public int Boardings { get; set; }

    public double OccupancyPercentage { get; set; }

    public bool IsPeak { get; set; }
}

public class RouteOccupancyDto
{
    public Guid RouteId { get; set; }

    public string RouteNumber { get; set; } = string.Empty;

    public string RouteName { get; set; } = string.Empty;

    public int TotalBoardings { get; set; }

    public int PeakHour { get; set; }

    public int PeakHourBoardings { get; set; }

    public double AverageBoardingsPerHour { get; set; }

    public int StopCount { get; set; }
}

public class DayOfWeekOccupancyDto
{
    public int DayOfWeek { get; set; }

    public string DayName { get; set; } = string.Empty;

    public int Boardings { get; set; }

    public double SharePercentage { get; set; }
}

// ===== Task #7: Ridership Analytics =====

public class RidershipRequestDto
{
    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    public Guid? RouteId { get; set; }
}

public class RidershipResponseDto
{
    public RidershipSummaryDto Summary { get; set; } = new();

    public List<RouteRidershipDto> RouteBreakdown { get; set; } = new();

    public List<ChannelRidershipDto> ChannelBreakdown { get; set; } = new();
}

public class RidershipSummaryDto
{
    public int TotalBoardings { get; set; }

    public int UniqueRoutes { get; set; }

    public int TotalStopsAcrossRoutes { get; set; }

    public DateTime PeriodFrom { get; set; }

    public DateTime PeriodTo { get; set; }
}

public class RouteRidershipDto
{
    public Guid RouteId { get; set; }

    public string RouteNumber { get; set; } = string.Empty;

    public string RouteName { get; set; } = string.Empty;

    public int TotalBoardings { get; set; }

    public double SharePercentage { get; set; }

    public int StopCount { get; set; }

    public int PeakHour { get; set; }

    public int PeakHourBoardings { get; set; }

    public int QrValidations { get; set; }

    public int OnboardSales { get; set; }

    public int Transfers { get; set; }

    public string OptimizationSuggestion { get; set; } = string.Empty;
}

public class ChannelRidershipDto
{
    public string Channel { get; set; } = string.Empty; // QR-валідація, Бортові продажі, Пересадки

    public int Boardings { get; set; }

    public double SharePercentage { get; set; }
}