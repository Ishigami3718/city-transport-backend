using CityTransport.Data;
using CityTransport.DTOs.Ridership;
using CityTransport.Entities;
using Microsoft.EntityFrameworkCore;
using Route = CityTransport.Entities.Route;

namespace CityTransport.Services;

public class RidershipAnalyticsService : IRidershipAnalyticsService
{
    private readonly AppDbContext _context;

    // Default passengers per hour per route used as 100% occupancy baseline.
    // No vehicle capacity data exists in the model, so we use a reasonable planning constant.
    private const double DefaultCapacityPerHour = 30.0;

    public RidershipAnalyticsService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<OccupancyResponseDto> GetRouteOccupancyAsync(OccupancyRequestDto request)
    {
        var from = request.From ?? DateTime.UtcNow.AddDays(-7);
        var to = (request.To ?? DateTime.UtcNow).Date.AddDays(1).AddTicks(-1);

        // --- Source 1: successful ticket validations (actual boardings) ---
        var validationsQuery = _context.TicketValidations
            .Include(v => v.Route)
            .Where(v => v.IsSuccess)
            .Where(v => v.ScannedAt >= from && v.ScannedAt <= to);

        // --- Source 2: paid orders whose ticket was never validated (onboard sales without validation) ---
        var unvalidatedOrdersQuery = _context.Orders
            .Include(o => o.Route)
            .Include(o => o.Ticket)
            .Where(o => o.Status == OrderStatus.Paid)
            .Where(o => o.CreatedAt >= from && o.CreatedAt <= to)
            .Where(o => !_context.TicketValidations
                .Any(tv => tv.TicketId == o.Ticket!.Id && tv.IsSuccess));

        if (request.RouteId.HasValue)
        {
            validationsQuery = validationsQuery.Where(v => v.RouteId == request.RouteId.Value);
            unvalidatedOrdersQuery = unvalidatedOrdersQuery.Where(o => o.RouteId == request.RouteId.Value);
        }

        if (request.DayOfWeek.HasValue)
        {
            var dow = request.DayOfWeek.Value;
            validationsQuery = validationsQuery.Where(v =>
                (int)v.ScannedAt.DayOfWeek == dow);
            unvalidatedOrdersQuery = unvalidatedOrdersQuery.Where(o =>
                (int)o.CreatedAt.DayOfWeek == dow);
        }

        if (request.HourFrom.HasValue)
        {
            var hf = request.HourFrom.Value;
            validationsQuery = validationsQuery.Where(v => v.ScannedAt.Hour >= hf);
            unvalidatedOrdersQuery = unvalidatedOrdersQuery.Where(o => o.CreatedAt.Hour >= hf);
        }

        if (request.HourTo.HasValue)
        {
            var ht = request.HourTo.Value;
            validationsQuery = validationsQuery.Where(v => v.ScannedAt.Hour <= ht);
            unvalidatedOrdersQuery = unvalidatedOrdersQuery.Where(o => o.CreatedAt.Hour <= ht);
        }

        var validations = await validationsQuery.ToListAsync();
        var unvalidatedOrders = await unvalidatedOrdersQuery.ToListAsync();

        // Combine boardings: each validation = 1 boarding, each unvalidated paid order = Quantity boardings
        var allBoardings = new List<(DateTime OccurredAt, Guid? RouteId, int Count)>();
        allBoardings.AddRange(validations.Select(v => (v.ScannedAt, v.RouteId, 1)));
        allBoardings.AddRange(unvalidatedOrders.Select(o => (o.CreatedAt, o.RouteId, o.Quantity)));

        // --- Summary ---
        var totalBoardings = allBoardings.Sum(b => b.Count);
        var uniqueRoutes = allBoardings
            .Where(b => b.RouteId.HasValue)
            .Select(b => b.RouteId!.Value)
            .Distinct()
            .Count();

        // Peak hour across all data
        var peakHourGroup = allBoardings
            .GroupBy(b => b.OccurredAt.Hour)
            .OrderByDescending(g => g.Sum(b => b.Count))
            .FirstOrDefault();
        var peakHour = peakHourGroup?.Key ?? 0;
        var peakHourBoardings = peakHourGroup?.Sum(b => b.Count) ?? 0;

        // Peak day of week
        var peakDowGroup = allBoardings
            .GroupBy(b => (int)b.OccurredAt.DayOfWeek)
            .OrderByDescending(g => g.Sum(b => b.Count))
            .FirstOrDefault();
        var peakDow = peakDowGroup?.Key ?? 0;
        var peakDowName = GetDayName(peakDow);

        var avgPerHour = allBoardings.Count > 0
            ? totalBoardings / (double)Math.Max(1, GetHoursInRange(from, to))
            : 0;

        // --- Hourly breakdown ---
        var hourlyBreakdown = allBoardings
            .GroupBy(b => new { b.OccurredAt.Hour, b.OccurredAt.DayOfWeek, RouteId = b.RouteId })
            .Select(g => new HourlyOccupancyDto
            {
                Hour = g.Key.Hour,
                DayOfWeek = (int)g.Key.DayOfWeek,
                DayName = GetDayName((int)g.Key.DayOfWeek),
                RouteId = g.Key.RouteId,
                RouteNumber = string.Empty,
                RouteName = string.Empty,
                Boardings = g.Sum(b => b.Count),
                OccupancyPercentage = Math.Round(g.Sum(b => b.Count) / DefaultCapacityPerHour * 100, 1),
                IsPeak = g.Key.Hour == peakHour
            })
            .ToList();

        // Fill route names/number for hourly entries
        foreach (var entry in hourlyBreakdown.Where(h => h.RouteId.HasValue))
        {
            var routeId = entry.RouteId!.Value;
            var route = await _context.Routes.FindAsync(routeId);
            if (route != null)
            {
                entry.RouteNumber = route.Number;
                entry.RouteName = route.Name;
            }
        }

        hourlyBreakdown = hourlyBreakdown
            .OrderBy(h => h.DayOfWeek)
            .ThenBy(h => h.Hour)
            .ThenBy(h => h.RouteNumber)
            .ToList();

        // --- Route breakdown ---
        var routeBreakdown = allBoardings
            .Where(b => b.RouteId.HasValue)
            .GroupBy(b => b.RouteId!.Value)
            .Select(g =>
            {
                var routeBoardings = g.Sum(b => b.Count);
                var peakHr = g
                    .GroupBy(b => b.OccurredAt.Hour)
                    .OrderByDescending(hg => hg.Sum(b => b.Count))
                    .FirstOrDefault();
                return new
                {
                    RouteId = g.Key,
                    RouteBoardings = routeBoardings,
                    PeakHour = peakHr?.Key ?? 0,
                    PeakHourBoardings = peakHr?.Sum(b => b.Count) ?? 0
                };
            })
            .ToList();

        var routeOccupancyDtos = new List<RouteOccupancyDto>();
        foreach (var rb in routeBreakdown)
        {
            var route = await _context.Routes
                .Include(r => r.RouteStops)
                .FirstOrDefaultAsync(r => r.Id == rb.RouteId);
            if (route == null) continue;

            var hoursInRange = Math.Max(1, GetHoursInRange(from, to));
            routeOccupancyDtos.Add(new RouteOccupancyDto
            {
                RouteId = route.Id,
                RouteNumber = route.Number,
                RouteName = route.Name,
                TotalBoardings = rb.RouteBoardings,
                PeakHour = rb.PeakHour,
                PeakHourBoardings = rb.PeakHourBoardings,
                AverageBoardingsPerHour = Math.Round(rb.RouteBoardings / (double)hoursInRange, 2),
                StopCount = route.RouteStops.Count
            });
        }

        routeOccupancyDtos = routeOccupancyDtos
            .OrderByDescending(r => r.TotalBoardings)
            .ToList();

        // --- Day of week breakdown ---
        var dayOfWeekBreakdown = allBoardings
            .GroupBy(b => new { DayOfWeek = (int)b.OccurredAt.DayOfWeek })
            .Select(g => new DayOfWeekOccupancyDto
            {
                DayOfWeek = g.Key.DayOfWeek,
                DayName = GetDayName(g.Key.DayOfWeek),
                Boardings = g.Sum(b => b.Count),
                SharePercentage = totalBoardings > 0
                    ? Math.Round(g.Sum(b => b.Count) / (double)totalBoardings * 100, 1)
                    : 0
            })
            .OrderBy(d => d.DayOfWeek)
            .ToList();

        return new OccupancyResponseDto
        {
            Summary = new OccupancySummaryDto
            {
                TotalBoardings = totalBoardings,
                UniqueRoutes = uniqueRoutes,
                PeakHour = peakHour,
                PeakHourBoardings = peakHourBoardings,
                PeakDayOfWeek = peakDow,
                PeakDayName = peakDowName,
                AverageOccupancyPerHour = Math.Round(avgPerHour, 2),
                PeriodFrom = from,
                PeriodTo = to
            },
            HourlyBreakdown = hourlyBreakdown,
            RouteBreakdown = routeOccupancyDtos,
            DayOfWeekBreakdown = dayOfWeekBreakdown
        };
    }

    public async Task<RidershipResponseDto> GetRouteRidershipAsync(RidershipRequestDto request)
    {
        var from = request.From ?? DateTime.UtcNow.AddDays(-30);
        var to = (request.To ?? DateTime.UtcNow).Date.AddDays(1).AddTicks(-1);

        // --- Source 1: successful ticket validations (QR-валідація) ---
        var validationsQuery = _context.TicketValidations
            .Include(v => v.Route)
            .Where(v => v.IsSuccess)
            .Where(v => v.ScannedAt >= from && v.ScannedAt <= to);

        // --- Source 2: paid orders never validated (бортові продажі) ---
        var unvalidatedOrdersQuery = _context.Orders
            .Include(o => o.Route)
            .Include(o => o.Ticket)
            .Where(o => o.Status == OrderStatus.Paid)
            .Where(o => o.CreatedAt >= from && o.CreatedAt <= to)
            .Where(o => !_context.TicketValidations
                .Any(tv => tv.TicketId == o.Ticket!.Id && tv.IsSuccess));

        if (request.RouteId.HasValue)
        {
            validationsQuery = validationsQuery.Where(v => v.RouteId == request.RouteId.Value);
            unvalidatedOrdersQuery = unvalidatedOrdersQuery.Where(o => o.RouteId == request.RouteId.Value);
        }

        var validations = await validationsQuery.ToListAsync();
        var unvalidatedOrders = await unvalidatedOrdersQuery.ToListAsync();

        // Combine all boardings with channel info
        var allBoardings = new List<(DateTime OccurredAt, Guid? RouteId, int Count, string Channel)>();
        allBoardings.AddRange(validations.Select(v => (v.ScannedAt, v.RouteId, 1, "QR-валідація")));
        allBoardings.AddRange(unvalidatedOrders.Select(o => (o.CreatedAt, o.RouteId, o.Quantity, "Бортові продажі")));

        // --- Summary ---
        var totalBoardings = allBoardings.Sum(b => b.Count);
        var uniqueRoutes = allBoardings
            .Where(b => b.RouteId.HasValue)
            .Select(b => b.RouteId!.Value)
            .Distinct()
            .Count();

        // --- Channel breakdown ---
        var channelBreakdown = allBoardings
            .GroupBy(b => b.Channel)
            .Select(g => new ChannelRidershipDto
            {
                Channel = g.Key,
                Boardings = g.Sum(b => b.Count),
                SharePercentage = totalBoardings > 0
                    ? Math.Round(g.Sum(b => b.Count) / (double)totalBoardings * 100, 1)
                    : 0
            })
            .OrderByDescending(c => c.Boardings)
            .ToList();

        // --- Route breakdown ---
        var routeGroups = allBoardings
            .Where(b => b.RouteId.HasValue)
            .GroupBy(b => b.RouteId!.Value);

        var routeDtos = new List<RouteRidershipDto>();
        foreach (var group in routeGroups)
        {
            var route = await _context.Routes
                .Include(r => r.RouteStops)
                .FirstOrDefaultAsync(r => r.Id == group.Key);
            if (route == null) continue;

            var routeBoardings = group.Sum(b => b.Count);
            var qrValidations = group.Where(b => b.Channel == "QR-валідація").Sum(b => b.Count);
            var onboardSales = group.Where(b => b.Channel == "Бортові продажі").Sum(b => b.Count);

            var peakHr = group
                .GroupBy(b => b.OccurredAt.Hour)
                .OrderByDescending(hg => hg.Sum(b => b.Count))
                .FirstOrDefault();

            var share = totalBoardings > 0
                ? Math.Round(routeBoardings / (double)totalBoardings * 100, 1)
                : 0;

            var suggestion = GenerateOptimizationSuggestion(route, routeBoardings, share, peakHr?.Key ?? 0);

            routeDtos.Add(new RouteRidershipDto
            {
                RouteId = route.Id,
                RouteNumber = route.Number,
                RouteName = route.Name,
                TotalBoardings = routeBoardings,
                SharePercentage = share,
                StopCount = route.RouteStops.Count,
                PeakHour = peakHr?.Key ?? 0,
                PeakHourBoardings = peakHr?.Sum(b => b.Count) ?? 0,
                QrValidations = qrValidations,
                OnboardSales = onboardSales,
                Transfers = 0,
                OptimizationSuggestion = suggestion
            });
        }

        routeDtos = routeDtos
            .OrderByDescending(r => r.TotalBoardings)
            .ToList();

        return new RidershipResponseDto
        {
            Summary = new RidershipSummaryDto
            {
                TotalBoardings = totalBoardings,
                UniqueRoutes = uniqueRoutes,
                TotalStopsAcrossRoutes = routeDtos.Sum(r => r.StopCount),
                PeriodFrom = from,
                PeriodTo = to
            },
            RouteBreakdown = routeDtos,
            ChannelBreakdown = channelBreakdown
        };
    }

    private static string GetDayName(int dayOfWeek)
    {
        return dayOfWeek switch
        {
            0 => "Неділя",
            1 => "Понеділок",
            2 => "Вівторок",
            3 => "Середа",
            4 => "Четвер",
            5 => "П’ятниця",
            6 => "Субота",
            _ => "Невідомо"
        };
    }

    private static int GetHoursInRange(DateTime from, DateTime to)
    {
        var span = to - from;
        return Math.Max(1, (int)Math.Ceiling(span.TotalHours));
    }

    private static string GenerateOptimizationSuggestion(Route route, int boardings, double share, int peakHour)
    {
        var suggestions = new List<string>();

        if (share < 5 && boardings < 50)
        {
            suggestions.Add("Низький пасажиропоток — розглянути скорочення частоти рейсів або об’єднання з іншим маршрутом.");
        }
        else if (share > 25)
        {
            suggestions.Add("Високий пасажиропоток — розглянути збільшення частоти рейсів у пікові години.");
        }

        if (route.RouteStops.Count > 15)
        {
            suggestions.Add($"Багато зупинок ({route.RouteStops.Count}) — можливе утолнення; розглянути скорочення маршруту або додаткові авто.");
        }

        if (peakHour >= 7 && peakHour <= 9)
        {
            suggestions.Add("Пікове навантаження вранці (7–9) — зміцнити ранкові рейси.");
        }
        else if (peakHour >= 17 && peakHour <= 19)
        {
            suggestions.Add("Пікове навантаження ввечері (17–19) — зміцнити вечірні рейси.");
        }

        if (suggestions.Count == 0)
        {
            suggestions.Add("Пасажиропоток стабільний — поточний розклад відповідає попиту.");
        }

        return string.Join(" ", suggestions);
    }
}