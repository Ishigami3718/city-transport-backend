using CityTransport.Data;
using CityTransport.DTOs.Conductor;
using CityTransport.DTOs.Shifts;
using CityTransport.Entities;
using CityTransport.Services;
using CityTransport.Utils.TicketUtils;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Route = CityTransport.Entities.Route;

namespace CityTransport.Tests;

public class ConductorServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _dbContext;
    private readonly Guid _inspectorId = Guid.NewGuid();
    private readonly Guid _routeId = Guid.NewGuid();
    private readonly Guid _activeTariffId = Guid.NewGuid();
    private readonly Guid _inactiveTariffId = Guid.NewGuid();

    public ConductorServiceTests()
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
            Id = _inspectorId,
            Email = "conductor@citytransport.local",
            FullName = "Кондуктор Олена",
            Role = UserRoles.Controller
        });

        _dbContext.Routes.Add(new Route
        {
            Id = _routeId,
            Number = "7",
            Name = "Центр - Левандівка"
        });

        _dbContext.Tariffs.AddRange(
            new Tariff { Id = _activeTariffId, Name = "Разовий", Price = 15.00m, DurationMinutes = 60, IsActive = true },
            new Tariff { Id = _inactiveTariffId, Name = "Архівний", Price = 10.00m, DurationMinutes = 60, IsActive = false }
        );

        _dbContext.SaveChanges();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task SellTicketAsync_WithActiveShift_CreatesGuestOrderTransactionAndTicket()
    {
        var shiftService = new ShiftService(_dbContext);
        var shift = await shiftService.StartShiftAsync(_inspectorId, new StartShiftRequestDto
        {
            RouteId = _routeId,
            VehicleNumber = "BC9999AA"
        });

        var mockQr = new Mock<IQRCodeGeneratorService>();
        mockQr.Setup(q => q.GenerateEncryptedPayload(It.IsAny<string>())).Returns("GUEST_ENCRYPTED_QR");
        mockQr.Setup(q => q.GenerateQRCodeImage("GUEST_ENCRYPTED_QR")).Returns("BASE64_PNG_DATA");

        var service = new ConductorService(_dbContext, mockQr.Object);

        var result = await service.SellTicketAsync(_inspectorId, new SellTicketRequestDto
        {
            TariffId = _activeTariffId,
            PaymentMethod = PaymentMethod.Cash,
            Quantity = 2
        });

        Assert.Equal(30.00m, result.TotalAmount);
        Assert.Equal("Cash", result.PaymentMethod);
        Assert.Equal(shift.Id, result.ShiftId);
        Assert.Equal(_routeId, result.RouteId);
        Assert.Equal("7", result.RouteNumber);
        Assert.Equal("GUEST_ENCRYPTED_QR", result.QrCodePayload);
        Assert.Equal("BASE64_PNG_DATA", result.QrCodeImageBase64);

        var order = await _dbContext.Orders.FindAsync(result.OrderId);
        Assert.NotNull(order);
        Assert.Null(order!.UserId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(PaymentMethod.Cash, order.PaymentMethod);
        Assert.Equal(_inspectorId, order.SoldByInspectorId);

        var ticket = await _dbContext.Tickets.FindAsync(result.TicketId);
        Assert.NotNull(ticket);
        Assert.Null(ticket!.UserId);
        Assert.Equal(TicketStatus.Active, ticket.Status);

        var tx = await _dbContext.Transactions.FirstOrDefaultAsync(t => t.OrderId == order.Id);
        Assert.NotNull(tx);
        Assert.Equal("Cash", tx!.PaymentProvider);
        Assert.Equal(30.00m, tx.Amount);
    }

    [Fact]
    public async Task SellTicketAsync_WhenTariffInactive_ThrowsInvalidOperationException()
    {
        var mockQr = new Mock<IQRCodeGeneratorService>();
        var service = new ConductorService(_dbContext, mockQr.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SellTicketAsync(_inspectorId, new SellTicketRequestDto
        {
            TariffId = _inactiveTariffId,
            PaymentMethod = PaymentMethod.Terminal
        }));
    }
}
