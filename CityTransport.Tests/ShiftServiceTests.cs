using CityTransport.Data;
using CityTransport.DTOs.Auth;
using CityTransport.DTOs.Shifts;
using CityTransport.Entities;
using CityTransport.Services;
using CityTransport.Utils.TicketUtils;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Route = CityTransport.Entities.Route;

namespace CityTransport.Tests;

public class ShiftServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _dbContext;
    private readonly Guid _driverId = Guid.NewGuid();
    private readonly Guid _route1Id = Guid.NewGuid();
    private readonly Guid _route2Id = Guid.NewGuid();

    public ShiftServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new AppDbContext(options);
        _dbContext.Database.EnsureCreated();

        _dbContext.Users.Add(new User
        {
            Id = _driverId,
            Email = "driver@citytransport.local",
            FullName = "Водій Іван",
            Role = UserRoles.Controller
        });

        _dbContext.Routes.AddRange(
            new Route { Id = _route1Id, Number = "1A", Name = "Вокзал - Центр" },
            new Route { Id = _route2Id, Number = "2B", Name = "Центр - Сихів" }
        );

        _dbContext.SaveChanges();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task StartShiftAsync_CreatesActiveShift_AndClosesPrevious()
    {
        var service = new ShiftService(_dbContext);

        var first = await service.StartShiftAsync(_driverId, new StartShiftRequestDto
        {
            RouteId = _route1Id,
            VehicleNumber = "BC1234AA"
        });

        Assert.True(first.IsActive);
        Assert.Equal("1A", first.RouteNumber);
        Assert.Equal("BC1234AA", first.VehicleNumber);

        var second = await service.StartShiftAsync(_driverId, new StartShiftRequestDto
        {
            RouteId = _route2Id,
            VehicleNumber = "BC5678BB"
        });

        Assert.True(second.IsActive);
        Assert.Equal("2B", second.RouteNumber);

        var firstInDb = await _dbContext.Shifts.FindAsync(first.Id);
        Assert.NotNull(firstInDb);
        Assert.False(firstInDb!.IsActive);
        Assert.NotNull(firstInDb.EndedAt);
    }

    [Fact]
    public async Task EndShiftAsync_ClosesActiveShift()
    {
        var service = new ShiftService(_dbContext);
        await service.StartShiftAsync(_driverId, new StartShiftRequestDto
        {
            RouteId = _route1Id,
            VehicleNumber = "BC1234AA"
        });

        var ended = await service.EndShiftAsync(_driverId);

        Assert.NotNull(ended);
        Assert.False(ended!.IsActive);
        Assert.NotNull(ended.EndedAt);

        var current = await service.GetCurrentShiftAsync(_driverId);
        Assert.Null(current);
    }

    [Fact]
    public async Task VerifyAndUseTicketAsync_LogsValidationToHistory_AndFiltersByShift()
    {
        var shiftService = new ShiftService(_dbContext);
        var shift = await shiftService.StartShiftAsync(_driverId, new StartShiftRequestDto
        {
            RouteId = _route1Id,
            VehicleNumber = "BC1234AA"
        });

        var tariff = new Tariff { Id = Guid.NewGuid(), Name = "Разовий", Price = 15m, DurationMinutes = 60, IsActive = true };
        var order = new Order { Id = Guid.NewGuid(), UserId = _driverId, TariffId = tariff.Id, RouteId = _route1Id, TotalAmount = 15m, Status = OrderStatus.Paid };
        var ticketId = Guid.NewGuid();
        var ticket = new Ticket
        {
            Id = ticketId,
            UserId = _driverId,
            OrderId = order.Id,
            QrCodePayload = "VALID_QR",
            Status = TicketStatus.Active,
            PurchasedAt = DateTime.UtcNow.AddMinutes(-1),
            ValidUntil = DateTime.UtcNow.AddMinutes(59)
        };
        _dbContext.Tariffs.Add(tariff);
        _dbContext.Orders.Add(order);
        _dbContext.Tickets.Add(ticket);
        await _dbContext.SaveChangesAsync();

        var mockQr = new Mock<IQRCodeGeneratorService>();
        var outId = ticketId.ToString();
        var outTime = DateTime.UtcNow;
        mockQr.Setup(q => q.TryDecryptPayload("VALID_QR", out outId, out outTime)).Returns(true);
        var mockLogger = new Mock<ILogger<TicketService>>();

        var ticketService = new TicketService(_dbContext, mockQr.Object, mockLogger.Object);

        // First scan -> valid
        var res1 = await ticketService.VerifyAndUseTicketAsync("VALID_QR", _driverId, null, null);
        Assert.True(res1.IsValid);

        // Second scan -> already used
        var res2 = await ticketService.VerifyAndUseTicketAsync("VALID_QR", _driverId, null, null);
        Assert.False(res2.IsValid);

        var scans = (await ticketService.GetInspectorScansAsync(_driverId, shiftId: shift.Id)).ToList();
        Assert.Equal(2, scans.Count);
        Assert.Contains(scans, s => s.IsSuccess && s.ShiftId == shift.Id && s.RouteId == _route1Id);
        Assert.Contains(scans, s => !s.IsSuccess && s.TicketId == ticketId);
    }

    [Fact]
    public async Task AuthService_RegisterAndLogin_VerifiesPasswordHash()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "SuperSecretKeyForJwtAuthenticationThatIsLongEnough123!",
                ["Jwt:Issuer"] = "CityTransportApi",
                ["Jwt:Audience"] = "CityTransportUser"
            })
            .Build();

        var authService = new AuthService(_dbContext, config);

        var registered = await authService.RegisterAsync(new RegisterRequestDto
        {
            Email = "newdriver@citytransport.local",
            FullName = "Новий Водій",
            Password = "StrongPassword123!",
            Role = UserRoles.Controller
        });

        Assert.False(string.IsNullOrWhiteSpace(registered.Token));

        var loginOk = await authService.LoginAsync(new LoginRequestDto
        {
            Email = "newdriver@citytransport.local",
            Password = "StrongPassword123!"
        });
        Assert.Equal(registered.UserId, loginOk.UserId);

        await Assert.ThrowsAsync<InvalidOperationException>(() => authService.LoginAsync(new LoginRequestDto
        {
            Email = "newdriver@citytransport.local",
            Password = "WrongPassword!"
        }));
    }
}
