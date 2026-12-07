using CityTransport.Data;
using CityTransport.DTOs.Purchases;
using CityTransport.Entities;
using CityTransport.Services.Payments;
using Microsoft.EntityFrameworkCore;
using CityTransport.Utils.TicketUtils;

namespace CityTransport.Services;

public class PurchaseService : IPurchaseService
{
    private readonly AppDbContext _context;
    private readonly IPaymentGateway _paymentGateway;

    private readonly IQRCodeGeneratorService _qrCodeGeneratorService;

    public PurchaseService(AppDbContext context, IPaymentGateway paymentGateway, IQRCodeGeneratorService qrCodeGeneratorService)
    {
        _context = context;
        _paymentGateway = paymentGateway;
        _qrCodeGeneratorService = qrCodeGeneratorService;
    }

    public PurchaseService(AppDbContext context, IQRCodeGeneratorService qrCodeGeneratorService) : this(context, new MonobankPaymentGateway(), qrCodeGeneratorService)
    {
    }

    public async Task<CreatePurchaseResponseDto> CreatePurchaseAsync(CreatePurchaseRequestDto request, Guid userId)
    {
        if (request.Quantity <= 0)
        {
            throw new InvalidOperationException("Кількість квитків має бути більшою за 0.");
        }

        // Перевіряємо користувача і його баланс
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new KeyNotFoundException($"Користувача з ID '{userId}' не знайдено.");

        // Перевіряємо, чи існує тариф у базі
        var tariff = await _context.Tariffs
            .Include(t => t.Routes)
            .FirstOrDefaultAsync(t => t.Id == request.TariffId)
            ?? throw new KeyNotFoundException($"Тариф з ID '{request.TariffId}' не знайдено.");

        if (!tariff.IsActive)
        {
            throw new InvalidOperationException($"Тариф '{tariff.Name}' неактивний.");
        }

        // Перевіряємо, чи існує маршрут у базі (якщо переданий)
        if (request.RouteId.HasValue)
        {
            var routeExists = await _context.Routes.AnyAsync(r => r.Id == request.RouteId.Value);
            if (!routeExists)
            {
                throw new KeyNotFoundException($"Маршрут з ID '{request.RouteId.Value}' не знайдено.");
            }

            // Якщо тариф прив'язаний до маршрутів — перевіряємо, чи підходить обраний маршрут
            if (tariff.Routes.Any() && !tariff.Routes.Any(r => r.Id == request.RouteId.Value))
            {
                throw new InvalidOperationException($"Тариф '{tariff.Name}' не діє на обраний маршрут.");
            }
        }

        var totalAmount = tariff.Price * request.Quantity;

        if (user.Balance < totalAmount)
        {
            throw new InvalidOperationException($"Недостатньо коштів на балансі. Потрібно: {totalAmount:0.00}, доступно: {user.Balance:0.00}.");
        }

        // Списуємо кошти з балансу користувача
        user.Balance -= totalAmount;

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TariffId = request.TariffId,
            RouteId = request.RouteId,
            Quantity = request.Quantity,
            TotalAmount = totalAmount,
            Status = OrderStatus.Paid, // якщо у тебе окремий статус оплати — підстав його (або OrderStatus.Pending, якщо до оплати)
            CreatedAt = DateTime.UtcNow
        };

        _context.Orders.Add(order);

        var now = DateTime.UtcNow;
        var validUntil = tariff.DurationMinutes > 0
            ? now.AddMinutes(tariff.DurationMinutes)
            : now.AddHours(24); // запасний варіант, якщо у тарифу не задана тривалість у хвилинах

        var tickets = Enumerable.Range(0, request.Quantity).Select(_ =>
        {
            var ticketId = Guid.NewGuid();
            return new Ticket
            {
                Id = ticketId,
                OrderId = order.Id,
                UserId = userId,
                QrCodePayload = _qrCodeGeneratorService.GenerateEncryptedPayload(ticketId.ToString()),
                Status = TicketStatus.Active,
                PurchasedAt = now,
                ValidUntil = validUntil,
                FirstRouteId = request.RouteId,
                ValidationCount = 0,
                Version = 1
            };
        }).ToList();

        _context.Tickets.AddRange(tickets);

        await _context.SaveChangesAsync();

        // Генеруємо URL оплати через платіжний шлюз
        var paymentUrl = await _paymentGateway.CreatePaymentSessionAsync(order);

        // ResponseDto
        return new CreatePurchaseResponseDto
        {
            OrderId = order.Id,
            PaymentUrl = paymentUrl,
            TotalAmount = order.TotalAmount,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt
        };
    }

}