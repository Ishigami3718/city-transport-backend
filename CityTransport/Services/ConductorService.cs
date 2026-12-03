using CityTransport.Data;
using CityTransport.DTOs.Conductor;
using CityTransport.Entities;
using CityTransport.Utils.TicketUtils;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Services;

public class ConductorService : IConductorService
{
    private readonly AppDbContext _dbContext;
    private readonly IQRCodeGeneratorService _qrCodeGenerator;

    public ConductorService(AppDbContext dbContext, IQRCodeGeneratorService qrCodeGenerator)
    {
        _dbContext = dbContext;
        _qrCodeGenerator = qrCodeGenerator;
    }

    public async Task<SellTicketResponseDto> SellTicketAsync(Guid inspectorId, SellTicketRequestDto request)
    {
        var tariff = await _dbContext.Tariffs.FindAsync(request.TariffId)
            ?? throw new KeyNotFoundException($"Тариф з ID '{request.TariffId}' не знайдено.");

        if (!tariff.IsActive)
        {
            throw new InvalidOperationException($"Тариф '{tariff.Name}' неактивний.");
        }

        Guid? effectiveShiftId = request.ShiftId;
        Guid? effectiveRouteId = request.RouteId;
        string? routeNumber = null;

        if (!effectiveShiftId.HasValue)
        {
            var activeShift = await _dbContext.Shifts
                .Include(s => s.Route)
                .FirstOrDefaultAsync(s => s.UserId == inspectorId && s.IsActive);

            if (activeShift != null)
            {
                effectiveShiftId = activeShift.Id;
                effectiveRouteId ??= activeShift.RouteId;
                routeNumber = activeShift.Route?.Number;
            }
        }

        if (effectiveRouteId.HasValue && routeNumber == null)
        {
            var route = await _dbContext.Routes.FindAsync(effectiveRouteId.Value)
                ?? throw new KeyNotFoundException($"Маршрут з ID '{effectiveRouteId.Value}' не знайдено.");
            routeNumber = route.Number;
        }

        var now = DateTime.UtcNow;
        var quantity = Math.Max(1, request.Quantity);
        var totalAmount = tariff.Price * quantity;

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = null, // Гостьовий / бортовий продаж без акаунта пасажира
            TariffId = tariff.Id,
            RouteId = effectiveRouteId,
            Quantity = quantity,
            TotalAmount = totalAmount,
            Status = OrderStatus.Paid,
            PaymentMethod = request.PaymentMethod,
            SoldByInspectorId = inspectorId,
            ShiftId = effectiveShiftId,
            CreatedAt = now
        };

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            PaymentProvider = request.PaymentMethod.ToString(),
            ExternalTransactionId = $"ONBOARD-{order.Id:N}",
            Amount = totalAmount,
            Status = "success",
            ProcessedAt = now
        };

        var ticketId = Guid.NewGuid();
        var encryptedPayload = _qrCodeGenerator.GenerateEncryptedPayload(ticketId.ToString());
        var qrImageBase64 = _qrCodeGenerator.GenerateQRCodeImage(encryptedPayload);

        var ticket = new Ticket
        {
            Id = ticketId,
            UserId = null,
            OrderId = order.Id,
            QrCodePayload = encryptedPayload,
            Status = TicketStatus.Active,
            PurchasedAt = now,
            ValidUntil = now.AddMinutes(tariff.DurationMinutes)
        };

        _dbContext.Orders.Add(order);
        _dbContext.Transactions.Add(transaction);
        _dbContext.Tickets.Add(ticket);
        await _dbContext.SaveChangesAsync();

        return new SellTicketResponseDto
        {
            OrderId = order.Id,
            TicketId = ticket.Id,
            TariffName = tariff.Name,
            TotalAmount = order.TotalAmount,
            PaymentMethod = order.PaymentMethod.ToString(),
            RouteId = effectiveRouteId,
            RouteNumber = routeNumber,
            ShiftId = effectiveShiftId,
            QrCodePayload = encryptedPayload,
            QrCodeImageBase64 = qrImageBase64,
            PurchasedAt = ticket.PurchasedAt,
            ValidUntil = ticket.ValidUntil
        };
    }
}
