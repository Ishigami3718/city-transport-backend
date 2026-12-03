using CityTransport.Data;
using CityTransport.DTOs.Tickets;
using CityTransport.Entities;
using CityTransport.Services.Transfers;
using CityTransport.Utils.TicketUtils;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Services;

public class TicketService : ITicketService
{
    private readonly AppDbContext _dbContext;
    private readonly IQRCodeGeneratorService _qrCodeGeneratorService;
    private readonly ILogger<TicketService> _logger;
    private readonly ITransferWindowValidator _transferWindowValidator;

    public TicketService(
        AppDbContext dbContext,
        IQRCodeGeneratorService qrCodeGeneratorService,
        ILogger<TicketService> logger,
        ITransferWindowValidator? transferWindowValidator = null)
    {
        _dbContext = dbContext;
        _qrCodeGeneratorService = qrCodeGeneratorService;
        _logger = logger;
        _transferWindowValidator = transferWindowValidator ?? new TransferWindowValidator();
    }

    public async Task<IEnumerable<TicketDto>> GetUserTicketsAsync(Guid userId, bool onlyActive = false)
    {
        // Fetch tickets with navigation properties via Order
        var query = _dbContext.Tickets
            .Include(t => t.Order)
                .ThenInclude(o => o.Tariff)
            .Include(t => t.Order)
                .ThenInclude(o => o.Route)
            .Where(t => t.UserId == userId);

        var tickets = await query.ToListAsync();

        var now = DateTime.UtcNow;
        var hasUpdates = false;
        foreach (var ticket in tickets)
        {
            if (ticket.Status == TicketStatus.Active && ticket.ValidUntil <= now)
            {
                ticket.Status = TicketStatus.Expired;
                hasUpdates = true;
            }
        }

        if (hasUpdates)
        {
            await _dbContext.SaveChangesAsync();
        }

        if (onlyActive)
        {
            tickets = tickets.Where(t => t.Status == TicketStatus.Active && t.ValidUntil > now).ToList();
        }

        // Map entities to DTOs
        return tickets.Select(t => new TicketDto
        {
            Id = t.Id,
            OrderId = t.OrderId,
            UserId = t.UserId,
            TariffName = t.Order?.Tariff?.Name ?? "Standard Tariff",
            Price = t.Order?.Tariff?.Price ?? 0m,
            RouteNumber = t.Order?.Route?.Number,
            RouteName = t.Order?.Route?.Name,
            QrCodePayload = t.QrCodePayload,
            Status = t.Status,
            PurchasedAt = t.PurchasedAt,
            ValidUntil = t.ValidUntil
        }).OrderByDescending(t => t.PurchasedAt);
    }

    public async Task<TicketDto?> GetTicketByIdAsync(Guid ticketId, Guid userId)
    {
        var ticket = await _dbContext.Tickets
            .Include(t => t.Order)
                .ThenInclude(o => o.Tariff)
            .Include(t => t.Order)
                .ThenInclude(o => o.Route)
            .FirstOrDefaultAsync(t => t.Id == ticketId && t.UserId == userId);

        if (ticket == null)
            return null;

        // Auto-expire check
        if (ticket.Status == TicketStatus.Active && ticket.ValidUntil <= DateTime.UtcNow)
        {
            ticket.Status = TicketStatus.Expired;
            await _dbContext.SaveChangesAsync();
        }

        return new TicketDto
        {
            Id = ticket.Id,
            OrderId = ticket.OrderId,
            UserId = ticket.UserId,
            TariffName = ticket.Order?.Tariff?.Name ?? "Standard Tariff",
            Price = ticket.Order?.Tariff?.Price ?? 0m,
            RouteNumber = ticket.Order?.Route?.Number,
            RouteName = ticket.Order?.Route?.Name,
            QrCodePayload = ticket.QrCodePayload,
            Status = ticket.Status,
            PurchasedAt = ticket.PurchasedAt,
            ValidUntil = ticket.ValidUntil
        };
    }

    public async Task<TicketVerificationResultDto> VerifyAndUseTicketAsync(
        string encryptedPayload,
        Guid? inspectorId = null,
        Guid? routeId = null,
        Guid? shiftId = null)
    {
        Guid? effectiveShiftId = shiftId;
        Guid? effectiveRouteId = routeId;

        if (inspectorId.HasValue && !effectiveShiftId.HasValue)
        {
            var activeShift = await _dbContext.Shifts
                .FirstOrDefaultAsync(s => s.UserId == inspectorId.Value && s.IsActive);
            if (activeShift != null)
            {
                effectiveShiftId = activeShift.Id;
                effectiveRouteId ??= activeShift.RouteId;
            }
        }

        // Cryptographic verification and decryption of a QR code
        if (!_qrCodeGeneratorService.TryDecryptPayload(encryptedPayload, out var ticketGuidStr, out var generatedAt))
        {
            _logger.LogWarning("Failed to decrypt or verify QR code payload.");
            const string msg = "Недійсний або підроблений QR-код (помилка криптографічної перевірки).";
            await LogValidationAsync(null, inspectorId, effectiveRouteId, effectiveShiftId, false, msg);
            return new TicketVerificationResultDto
            {
                IsValid = false,
                Message = msg
            };
        }

        if (!Guid.TryParse(ticketGuidStr, out var ticketId))
        {
            const string msg = "Некоректний ідентифікатор квитка в payload.";
            await LogValidationAsync(null, inspectorId, effectiveRouteId, effectiveShiftId, false, msg);
            return new TicketVerificationResultDto
            {
                IsValid = false,
                Message = msg
            };
        }

        //Checking ticket status in the db
        var ticket = await _dbContext.Tickets
            .Include(t => t.Order)
                .ThenInclude(o => o.Tariff)
            .Include(t => t.Order)
                .ThenInclude(o => o.Route)
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null)
        {
            const string msg = "Квиток не знайдено в системі.";
            await LogValidationAsync(null, inspectorId, effectiveRouteId, effectiveShiftId, false, msg);
            return new TicketVerificationResultDto
            {
                IsValid = false,
                Message = msg
            };
        }

        var now = DateTime.UtcNow;

        if (ticket.Status == TicketStatus.Active && ticket.ValidUntil <= now)
        {
            ticket.Status = TicketStatus.Expired;
            await _dbContext.SaveChangesAsync();
        }

        if (ticket.Status == TicketStatus.Expired)
        {
            const string msg = "Термін дії квитка вичерпано.";
            await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, false, msg);
            return new TicketVerificationResultDto
            {
                IsValid = false,
                Message = msg,
                TicketId = ticket.Id,
                Status = ticket.Status.ToString(),
                ValidUntil = ticket.ValidUntil
            };
        }

        if (ticket.Status == TicketStatus.Used)
        {
            const string msg = "Цей квиток вже був використаний раніше!";
            await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, false, msg);
            return new TicketVerificationResultDto
            {
                IsValid = false,
                Message = msg,
                TicketId = ticket.Id,
                Status = ticket.Status.ToString(),
                ValidUntil = ticket.ValidUntil
            };
        }

        if (ticket.Status == TicketStatus.Active)
        {
            var allowsTransfers = ticket.Order?.Tariff?.AllowsTransfers == true;
            if (allowsTransfers)
            {
                var targetRouteId = effectiveRouteId ?? ticket.Order?.RouteId ?? Guid.Empty;
                var transferResult = _transferWindowValidator.ValidateTransfer(new TransferValidationRequest
                {
                    TicketId = ticket.Id,
                    PurchasedAt = ticket.PurchasedAt,
                    ValidUntil = ticket.ValidUntil,
                    Status = ticket.Status,
                    FirstRouteId = ticket.FirstRouteId,
                    TargetRouteId = targetRouteId,
                    ValidationTime = now,
                    LastValidationTime = ticket.LastValidatedAt
                });

                if (!transferResult.IsValid)
                {
                    await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, false, transferResult.Message);
                    return new TicketVerificationResultDto
                    {
                        IsValid = false,
                        Message = transferResult.Message,
                        TicketId = ticket.Id,
                        TariffName = ticket.Order?.Tariff?.Name,
                        RouteNumber = ticket.Order?.Route?.Number,
                        Status = ticket.Status.ToString(),
                        ValidUntil = ticket.ValidUntil
                    };
                }

                if (!ticket.FirstRouteId.HasValue && targetRouteId != Guid.Empty)
                {
                    ticket.FirstRouteId = targetRouteId;
                }

                ticket.LastValidatedAt = now;
                ticket.ValidationCount++;
                ticket.Version++;

                try
                {
                    await _dbContext.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    const string conflictMsg = "Квиток одночасно перевіряється іншим пристроєм. Спробуйте ще раз.";
                    await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, false, conflictMsg);
                    return new TicketVerificationResultDto
                    {
                        IsValid = false,
                        Message = conflictMsg,
                        TicketId = ticket.Id,
                        Status = ticket.Status.ToString(),
                        ValidUntil = ticket.ValidUntil
                    };
                }

                var transferMsg = ticket.ValidationCount == 1
                    ? "Квиток успішно перевірено (пересадковий режим активний)."
                    : transferResult.Message;

                _logger.LogInformation("Transfer ticket {TicketId} validated (count: {Count}).", ticket.Id, ticket.ValidationCount);
                await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, true, transferMsg);

                return new TicketVerificationResultDto
                {
                    IsValid = true,
                    Message = transferMsg,
                    TicketId = ticket.Id,
                    TariffName = ticket.Order?.Tariff?.Name,
                    RouteNumber = ticket.Order?.Route?.Number,
                    Status = ticket.Status.ToString(),
                    ValidUntil = ticket.ValidUntil
                };
            }

            ticket.Status = TicketStatus.Used;
            ticket.LastValidatedAt = now;
            ticket.ValidationCount++;
            ticket.Version++;

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                const string conflictMsg = "Квиток вже погашається іншим пристроєм. Перевірте статус повторно.";
                await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, false, conflictMsg);
                return new TicketVerificationResultDto
                {
                    IsValid = false,
                    Message = conflictMsg,
                    TicketId = ticket.Id,
                    Status = TicketStatus.Used.ToString(),
                    ValidUntil = ticket.ValidUntil
                };
            }

            _logger.LogInformation("Ticket {TicketId} successfully verified and marked as Used.", ticket.Id);
            const string msg = "Квиток успішно перевірено та погашено!";
            await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, true, msg);

            return new TicketVerificationResultDto
            {
                IsValid = true,
                Message = msg,
                TicketId = ticket.Id,
                TariffName = ticket.Order?.Tariff?.Name,
                RouteNumber = ticket.Order?.Route?.Number,
                Status = ticket.Status.ToString(),
                ValidUntil = ticket.ValidUntil
            };
        }

        const string unknownMsg = "Невідомий статус квитка.";
        await LogValidationAsync(ticket.Id, inspectorId, effectiveRouteId, effectiveShiftId, false, unknownMsg);
        return new TicketVerificationResultDto
        {
            IsValid = false,
            Message = unknownMsg
        };
    }

    public async Task<IEnumerable<TicketValidationDto>> GetInspectorScansAsync(
        Guid inspectorId,
        DateTime? from = null,
        DateTime? to = null,
        Guid? shiftId = null)
    {
        var query = _dbContext.TicketValidations
            .Include(tv => tv.Route)
            .Where(tv => tv.InspectorId == inspectorId);

        if (from.HasValue)
        {
            query = query.Where(tv => tv.ScannedAt >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(tv => tv.ScannedAt <= to.Value);
        }

        if (shiftId.HasValue)
        {
            query = query.Where(tv => tv.ShiftId == shiftId.Value);
        }

        var scans = await query
            .OrderByDescending(tv => tv.ScannedAt)
            .ToListAsync();

        return scans.Select(tv => new TicketValidationDto
        {
            Id = tv.Id,
            TicketId = tv.TicketId,
            InspectorId = tv.InspectorId,
            RouteId = tv.RouteId,
            RouteNumber = tv.Route?.Number,
            RouteName = tv.Route?.Name,
            ShiftId = tv.ShiftId,
            ScannedAt = tv.ScannedAt,
            IsSuccess = tv.IsSuccess,
            Message = tv.Message
        });
    }

    private async Task LogValidationAsync(
        Guid? ticketId,
        Guid? inspectorId,
        Guid? routeId,
        Guid? shiftId,
        bool isSuccess,
        string message)
    {
        if (!inspectorId.HasValue)
            return;

        var inspectorExists = await _dbContext.Users.AnyAsync(u => u.Id == inspectorId.Value);
        if (!inspectorExists)
        {
            _logger.LogWarning("Skipping TicketValidation log: Inspector {InspectorId} does not exist in Users table.", inspectorId.Value);
            return;
        }

        var validation = new TicketValidation
        {
            Id = Guid.NewGuid(),
            TicketId = ticketId,
            InspectorId = inspectorId.Value,
            RouteId = routeId,
            ShiftId = shiftId,
            ScannedAt = DateTime.UtcNow,
            IsSuccess = isSuccess,
            Message = message
        };

        _dbContext.TicketValidations.Add(validation);
        await _dbContext.SaveChangesAsync();
    }

    public Task<IEnumerable<string>> GetAvailableTicketTypesAsync()
    {
        //TODO: Implement logic to fetch available ticket types from the database or configuration and add types field in ticket entity(optional)
        throw new NotImplementedException();
    }
}