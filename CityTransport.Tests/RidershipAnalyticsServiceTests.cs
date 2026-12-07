using CityTransport.Data;
using CityTransport.DTOs.Ridership;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Tests;

public class RidershipAnalyticsServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _dbContext;
    private readonly IRidershipAnalyticsService _service;

    private readonly Guid _route1Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private readonly Guid _route2Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private readonly Guid _inspectorId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    public RidershipAnalyticsServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AppDbContext(options);
        _dbContext.Database.EnsureCreated();

        _dbContext.Routes.AddRange(
            new Route { Id = _route1Id, Number = "10", Name = "Центр - Вокзал", EstimatedDurationMinutes = 30 },
            new Route { Id = _route2Id, Number = "25", Name = "Вокзал - Спальний район", EstimatedDurationMinutes = 45 }
        );
        _dbContext.Users.Add(new User
        {
            Id = _inspectorId,
            Email = "inspector@test.com",
            FullName = "Тестовий Інспектор",
            Role = UserRoles.Inspector
        });
        _dbContext.SaveChanges();

        _service = new RidershipAnalyticsService(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    private async Task SeedBoardingsAsync()
    {
        var now = DateTime.UtcNow.Date;

        _dbContext.Orders.AddRange(
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                RouteId = _route1Id,
                Quantity = 2,
                TotalAmount = 30.00m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Cash,
                CreatedAt = now.AddHours(8),
                Ticket = new Ticket
                {
                    Id = Guid.NewGuid(),
                    Status = TicketStatus.Active,
                    PurchasedAt = now.AddHours(8),
                    ValidUntil = now.AddDays(1)
                }
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                RouteId = _route2Id,
                Quantity = 1,
                TotalAmount = 7.50m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Cash,
                CreatedAt = now.AddHours(17),
                Ticket = new Ticket
                {
                    Id = Guid.NewGuid(),
                    Status = TicketStatus.Active,
                    PurchasedAt = now.AddHours(17),
                    ValidUntil = now.AddDays(1)
                }
            }
        );

        var ticketWithValidationId = Guid.NewGuid();
        _dbContext.Orders.Add(new Order
        {
            Id = Guid.NewGuid(),
            TariffId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            RouteId = _route1Id,
            Quantity = 1,
            TotalAmount = 15.00m,
            Status = OrderStatus.Paid,
            PaymentMethod = PaymentMethod.Cash,
            CreatedAt = now.AddHours(12),
            Ticket = new Ticket
            {
                Id = ticketWithValidationId,
                Status = TicketStatus.Active,
                PurchasedAt = now.AddHours(12),
                ValidUntil = now.AddDays(1)
            }
        });

        _dbContext.Orders.Add(new Order
        {
            Id = Guid.NewGuid(),
            TariffId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            RouteId = _route1Id,
            Quantity = 5,
            TotalAmount = 75.00m,
            Status = OrderStatus.Pending,
            PaymentMethod = PaymentMethod.Online,
            CreatedAt = now.AddHours(14),
            Ticket = new Ticket
            {
                Id = Guid.NewGuid(),
                Status = TicketStatus.Active,
                PurchasedAt = now.AddHours(14),
                ValidUntil = now.AddDays(1)
            }
        });

        await _dbContext.SaveChangesAsync();

        _dbContext.TicketValidations.AddRange(
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                RouteId = _route1Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(8),
                IsSuccess = true
            },
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                RouteId = _route1Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(9),
                IsSuccess = true
            },
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                RouteId = _route2Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(17),
                IsSuccess = true
            },
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                RouteId = _route2Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(18),
                IsSuccess = true
            },
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                RouteId = _route1Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(8),
                IsSuccess = true
            },
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                RouteId = _route1Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(10),
                IsSuccess = false
            },
            new TicketValidation
            {
                Id = Guid.NewGuid(),
                TicketId = ticketWithValidationId,
                RouteId = _route1Id,
                InspectorId = _inspectorId,
                ScannedAt = now.AddHours(12),
                IsSuccess = true
            }
        );

        await _dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_CalculatesCorrectTotalBoardings()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto());
        Assert.Equal(9, report.Summary.TotalBoardings);
        Assert.Equal(2, report.Summary.UniqueRoutes);
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_FiltersByRoute()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto { RouteId = _route1Id });
        Assert.All(report.RouteBreakdown, r => Assert.Equal(_route1Id, r.RouteId));
        Assert.Single(report.RouteBreakdown);
        Assert.Equal(6, report.RouteBreakdown[0].TotalBoardings);
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_FiltersByDayOfWeek()
    {
        await SeedBoardingsAsync();
        var now = DateTime.UtcNow.Date;
        var dow = (int)now.DayOfWeek;
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto { DayOfWeek = dow });
        Assert.Equal(9, report.Summary.TotalBoardings);
        var otherDow = (dow + 1) % 7;
        var emptyReport = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto { DayOfWeek = otherDow });
        Assert.Equal(0, emptyReport.Summary.TotalBoardings);
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_FiltersByHourRange()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto { HourFrom = 8, HourTo = 9 });
        Assert.Equal(5, report.Summary.TotalBoardings);
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_IdentifiesPeakHour()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto());
        Assert.True(report.Summary.PeakHour >= 0 && report.Summary.PeakHour <= 23);
        Assert.True(report.Summary.PeakHourBoardings > 0);
        Assert.True(report.HourlyBreakdown.Any(h => h.IsPeak));
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_GroupsByRoute()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto());
        Assert.Equal(2, report.RouteBreakdown.Count);
        Assert.NotNull(report.RouteBreakdown.FirstOrDefault(r => r.RouteId == _route1Id));
        Assert.NotNull(report.RouteBreakdown.FirstOrDefault(r => r.RouteId == _route2Id));
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_NoData_ReturnsEmptyReport()
    {
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto());
        Assert.Equal(0, report.Summary.TotalBoardings);
        Assert.Equal(0, report.Summary.UniqueRoutes);
        Assert.Empty(report.HourlyBreakdown);
        Assert.Empty(report.RouteBreakdown);
        Assert.Empty(report.DayOfWeekBreakdown);
    }

    [Fact]
    public async Task GetRouteRidershipAsync_CalculatesCorrectTotals()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteRidershipAsync(new RidershipRequestDto());
        Assert.Equal(9, report.Summary.TotalBoardings);
        Assert.Equal(2, report.Summary.UniqueRoutes);
    }

    [Fact]
    public async Task GetRouteRidershipAsync_ChannelBreakdown()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteRidershipAsync(new RidershipRequestDto());
        var qrChannel = report.ChannelBreakdown.FirstOrDefault(c => c.Channel == "QR-валідація");
        var onboardChannel = report.ChannelBreakdown.FirstOrDefault(c => c.Channel == "Бортові продажі");
        Assert.NotNull(qrChannel);
        Assert.Equal(6, qrChannel.Boardings);
        Assert.NotNull(onboardChannel);
        Assert.Equal(3, onboardChannel.Boardings);
    }

    [Fact]
    public async Task GetRouteRidershipAsync_RouteBreakdownWithChannels()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteRidershipAsync(new RidershipRequestDto());
        Assert.Equal(2, report.RouteBreakdown.Count);
        var route1 = report.RouteBreakdown.FirstOrDefault(r => r.RouteId == _route1Id);
        Assert.NotNull(route1);
        Assert.Equal(6, route1.TotalBoardings);
        Assert.Equal(4, route1.QrValidations);
        Assert.Equal(2, route1.OnboardSales);
        Assert.False(string.IsNullOrEmpty(route1.OptimizationSuggestion));
    }

    [Fact]
    public async Task GetRouteRidershipAsync_NoData_ReturnsEmptyReport()
    {
        var report = await _service.GetRouteRidershipAsync(new RidershipRequestDto());
        Assert.Equal(0, report.Summary.TotalBoardings);
        Assert.Equal(0, report.Summary.UniqueRoutes);
        Assert.Empty(report.RouteBreakdown);
        Assert.Empty(report.ChannelBreakdown);
    }

    [Fact]
    public async Task GetRouteOccupancyAsync_AvoidsDoubleCounting()
    {
        await SeedBoardingsAsync();
        var report = await _service.GetRouteOccupancyAsync(new OccupancyRequestDto { RouteId = _route1Id });
        Assert.Equal(6, report.Summary.TotalBoardings);
    }
}