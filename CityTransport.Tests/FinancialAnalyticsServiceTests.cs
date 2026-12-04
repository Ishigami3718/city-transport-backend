using CityTransport.Data;
using CityTransport.DTOs.Analytics;
using CityTransport.Entities;
using CityTransport.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Tests;

public class FinancialAnalyticsServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _dbContext;
    private readonly IFinancialAnalyticsService _service;

    private readonly Guid _route1Id = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private readonly Guid _route2Id = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private readonly Guid _tariff1Id = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private readonly Guid _tariff2Id = Guid.Parse("88888888-8888-8888-8888-888888888888");

    public FinancialAnalyticsServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AppDbContext(options);
        _dbContext.Database.EnsureCreated();

        _dbContext.Routes.AddRange(
            new Route { Id = _route1Id, Number = "10", Name = "Центр - Вокзал" },
            new Route { Id = _route2Id, Number = "25", Name = "Вокзал - Спальний район" }
        );

        _dbContext.Tariffs.AddRange(
            new Tariff { Id = _tariff1Id, Name = "Загальний разовий", Price = 15.00m, DurationMinutes = 60 },
            new Tariff { Id = _tariff2Id, Name = "Студентський разовий", Price = 7.50m, DurationMinutes = 60 }
        );

        _dbContext.SaveChanges();

        _service = new FinancialAnalyticsService(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    private async Task SeedOrdersAsync()
    {
        var now = DateTime.UtcNow;

        _dbContext.Orders.AddRange(
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route1Id,
                Quantity = 2,
                TotalAmount = 30.00m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Online,
                CreatedAt = now.AddDays(-5)
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route1Id,
                Quantity = 1,
                TotalAmount = 15.00m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Cash,
                CreatedAt = now.AddDays(-4)
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff2Id,
                RouteId = _route2Id,
                Quantity = 3,
                TotalAmount = 22.50m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Terminal,
                CreatedAt = now.AddDays(-3)
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = null,
                Quantity = 1,
                TotalAmount = 15.00m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Online,
                CreatedAt = now.AddDays(-2)
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route2Id,
                Quantity = 1,
                TotalAmount = 15.00m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Cash,
                CreatedAt = now.AddDays(-1)
            }
        );

        _dbContext.Orders.AddRange(
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route1Id,
                Quantity = 1,
                TotalAmount = 100.00m,
                Status = OrderStatus.Pending,
                PaymentMethod = PaymentMethod.Online,
                CreatedAt = now.AddDays(-1)
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route1Id,
                Quantity = 1,
                TotalAmount = 50.00m,
                Status = OrderStatus.Cancelled,
                PaymentMethod = PaymentMethod.Cash,
                CreatedAt = now.AddDays(-1)
            },
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route1Id,
                Quantity = 1,
                TotalAmount = 25.00m,
                Status = OrderStatus.Expired,
                PaymentMethod = PaymentMethod.Terminal,
                CreatedAt = now.AddDays(-1)
            }
        );

        _dbContext.Orders.Add(
            new Order
            {
                Id = Guid.NewGuid(),
                TariffId = _tariff1Id,
                RouteId = _route1Id,
                Quantity = 5,
                TotalAmount = 75.00m,
                Status = OrderStatus.Paid,
                PaymentMethod = PaymentMethod.Online,
                CreatedAt = now.AddDays(-40)
            }
        );

        await _dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task GetRevenueReportAsync_DefaultRange_CalculatesCorrectSummary()
    {
        await SeedOrdersAsync();

        var report = await _service.GetRevenueReportAsync(new RevenueReportRequestDto());

        Assert.Equal(97.50m, report.Summary.TotalRevenue);
        Assert.Equal(8, report.Summary.TicketsSold);
        Assert.Equal(5, report.Summary.OrdersCount);
        Assert.Equal(19.50m, report.Summary.AverageCheck);
    }

    [Fact]
    public async Task GetRevenueReportAsync_WithFromToFilter_FiltersByDateRange()
    {
        await SeedOrdersAsync();
        var now = DateTime.UtcNow;

        var request = new RevenueReportRequestDto
        {
            From = now.AddDays(-2).Date,
            To = now.AddDays(-1).Date
        };
        var report = await _service.GetRevenueReportAsync(request);

        Assert.Equal(30.00m, report.Summary.TotalRevenue);
        Assert.Equal(2, report.Summary.OrdersCount);
        Assert.Equal(2, report.Summary.TicketsSold);
    }

    [Fact]
    public async Task GetRevenueReportAsync_WithRouteFilter_FiltersByRoute()
    {
        await SeedOrdersAsync();

        var request = new RevenueReportRequestDto { RouteId = _route2Id };
        var report = await _service.GetRevenueReportAsync(request);

        Assert.Equal(37.50m, report.Summary.TotalRevenue);
        Assert.Equal(2, report.Summary.OrdersCount);
        Assert.Equal(4, report.Summary.TicketsSold);
        Assert.All(report.RouteBreakdown, r => Assert.Equal(_route2Id, r.RouteId));
    }

    [Fact]
    public async Task GetRevenueReportAsync_WithPaymentMethodFilter_FiltersByPaymentMethod()
    {
        await SeedOrdersAsync();

        var request = new RevenueReportRequestDto { PaymentMethod = PaymentMethod.Cash };
        var report = await _service.GetRevenueReportAsync(request);

        Assert.Equal(30.00m, report.Summary.TotalRevenue);
        Assert.Equal(2, report.Summary.OrdersCount);
        Assert.All(report.PaymentMethodBreakdown, p => Assert.Equal("Cash", p.PaymentMethod));
    }

    [Fact]
    public async Task GetRevenueReportAsync_GroupsByPaymentMethod()
    {
        await SeedOrdersAsync();

        var report = await _service.GetRevenueReportAsync(new RevenueReportRequestDto());

        var online = report.PaymentMethodBreakdown.FirstOrDefault(p => p.PaymentMethod == "Online");
        var cash = report.PaymentMethodBreakdown.FirstOrDefault(p => p.PaymentMethod == "Cash");
        var terminal = report.PaymentMethodBreakdown.FirstOrDefault(p => p.PaymentMethod == "Terminal");

        Assert.NotNull(online);
        Assert.Equal(45.00m, online.Revenue);
        Assert.Equal(3, online.TicketsSold);

        Assert.NotNull(cash);
        Assert.Equal(30.00m, cash.Revenue);
        Assert.Equal(2, cash.TicketsSold);

        Assert.NotNull(terminal);
        Assert.Equal(22.50m, terminal.Revenue);
        Assert.Equal(3, terminal.TicketsSold);
    }

    [Fact]
    public async Task GetRevenueReportAsync_GroupsByRoute_IncludingOrdersWithoutRoute()
    {
        await SeedOrdersAsync();

        var report = await _service.GetRevenueReportAsync(new RevenueReportRequestDto());

        var route1 = report.RouteBreakdown.FirstOrDefault(r => r.RouteId == _route1Id);
        var route2 = report.RouteBreakdown.FirstOrDefault(r => r.RouteId == _route2Id);
        var noRoute = report.RouteBreakdown.FirstOrDefault(r => r.RouteId == null);

        Assert.NotNull(route1);
        Assert.Equal("10", route1.RouteNumber);
        Assert.Equal("Центр - Вокзал", route1.RouteName);
        Assert.Equal(45.00m, route1.Revenue);

        Assert.NotNull(route2);
        Assert.Equal("25", route2.RouteNumber);
        Assert.Equal("Вокзал - Спальний район", route2.RouteName);
        Assert.Equal(37.50m, route2.Revenue);

        Assert.NotNull(noRoute);
        Assert.Equal("Без маршруту", noRoute.RouteName);
        Assert.Equal(15.00m, noRoute.Revenue);
        Assert.Equal(1, noRoute.TicketsSold);
    }

    [Fact]
    public async Task GetRevenueReportAsync_GroupsByTariff()
    {
        await SeedOrdersAsync();

        var report = await _service.GetRevenueReportAsync(new RevenueReportRequestDto());

        var tariff1 = report.TariffBreakdown.FirstOrDefault(t => t.TariffId == _tariff1Id);
        var tariff2 = report.TariffBreakdown.FirstOrDefault(t => t.TariffId == _tariff2Id);

        Assert.NotNull(tariff1);
        Assert.Equal("Загальний разовий", tariff1.TariffName);
        Assert.Equal(75.00m, tariff1.Revenue);
        Assert.Equal(5, tariff1.TicketsSold);

        Assert.NotNull(tariff2);
        Assert.Equal("Студентський разовий", tariff2.TariffName);
        Assert.Equal(22.50m, tariff2.Revenue);
        Assert.Equal(3, tariff2.TicketsSold);
    }

    [Fact]
    public async Task GetRevenueReportAsync_NoOrders_ReturnsEmptyReport()
    {
        var report = await _service.GetRevenueReportAsync(new RevenueReportRequestDto());

        Assert.Equal(0m, report.Summary.TotalRevenue);
        Assert.Equal(0, report.Summary.TicketsSold);
        Assert.Equal(0, report.Summary.OrdersCount);
        Assert.Equal(0m, report.Summary.AverageCheck);
        Assert.Empty(report.DailyRevenue);
        Assert.Empty(report.PaymentMethodBreakdown);
        Assert.Empty(report.RouteBreakdown);
        Assert.Empty(report.TariffBreakdown);
    }

    [Fact]
    public async Task GetRevenueReportAsync_DailyRevenue_GroupedByDate()
    {
        await SeedOrdersAsync();

        var report = await _service.GetRevenueReportAsync(new RevenueReportRequestDto());

        Assert.Equal(5, report.DailyRevenue.Count);
        Assert.True(report.DailyRevenue.All(d => !string.IsNullOrEmpty(d.Date)));
        Assert.True(report.DailyRevenue.All(d => d.Revenue > 0));
    }
}