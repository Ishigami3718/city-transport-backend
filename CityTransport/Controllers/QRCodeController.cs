using CityTransport.Data;
using CityTransport.Entities;
using CityTransport.Utils.TicketUtils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Controllers;

[Route("api/v1/[controller]")]
[ApiController]
public class QRCodeController : ControllerBase
{
    private readonly IQRCodeGeneratorService _qrCodeGeneratorService;
    private readonly AppDbContext _dbContext;

    public QRCodeController(
        IQRCodeGeneratorService qrCodeGeneratorService,
        AppDbContext dbContext)
    {
        _qrCodeGeneratorService = qrCodeGeneratorService;
        _dbContext = dbContext;
    }

    /// <summary>
    /// Генерація зображення QR-коду (доступно для пасажира або адміністратора)
    /// </summary>
    [HttpGet("generate")]
    [Authorize(Roles = UserRoles.PassengerOrAdmin)]
    public IActionResult GenerateQRCode([FromQuery] string data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return BadRequest(new { message = "Параметр data не може бути порожнім." });
        }

        var base64Png = _qrCodeGeneratorService.GenerateQRCodeImage(data);

        return Ok(new
        {
            qrCodeBase64 = base64Png,
            dataUri = $"data:image/png;base64,{base64Png}"
        });
    }

    /// <summary>
    /// Сканування та розпізнавання QR-коду мобільним пристроєм контролера/водія
    /// </summary>
    [HttpPost("scan")]
    [Authorize(Roles = UserRoles.ControllerOrAdmin)]
    public async Task<IActionResult> ScanQRCode([FromBody] string qrCodeData)
    {
        if (string.IsNullOrWhiteSpace(qrCodeData))
        {
            return BadRequest(new { message = "Порожній QR-код." });
        }

        if (!_qrCodeGeneratorService.TryDecryptPayload(qrCodeData, out var ticketGuidStr, out _) ||
            !Guid.TryParse(ticketGuidStr, out var ticketId))
        {
            return BadRequest(new { message = "Невалідний або пошкоджений QR-код." });
        }

        var ticket = await _dbContext.Tickets
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket is null)
        {
            return NotFound(new { message = "Квиток не знайдено." });
        }

        var now = DateTime.UtcNow;

        if (ticket.Status == TicketStatus.Expired || now > ticket.ValidUntil)
        {
            if (ticket.Status != TicketStatus.Expired)
            {
                ticket.Status = TicketStatus.Expired;
                ticket.Version += 1;
                await _dbContext.SaveChangesAsync();
            }

            return BadRequest(new
            {
                message = "Термін дії квитка закінчився.",
                status = ticket.Status.ToString(),
                validUntil = ticket.ValidUntil
            });
        }

        if (ticket.Status == TicketStatus.Used)
        {
            return Conflict(new
            {
                message = "Квиток уже використаний.",
                status = ticket.Status.ToString(),
                lastValidatedAt = ticket.LastValidatedAt,
                validationCount = ticket.ValidationCount
            });
        }

        ticket.ValidationCount += 1;
        ticket.LastValidatedAt = now;
        ticket.Status = TicketStatus.Used;
        ticket.Version += 1;

        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Квиток щойно оновився іншим запитом. Спробуйте ще раз." });
        }

        return Ok(new
        {
            valid = true,
            ticketId = ticket.Id,
            status = ticket.Status.ToString(),
            validationCount = ticket.ValidationCount,
            lastValidatedAt = ticket.LastValidatedAt,
            validUntil = ticket.ValidUntil
        });
    }
}