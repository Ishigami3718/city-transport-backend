using System.Security.Claims;
using CityTransport.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CityTransport.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class BalanceController : ControllerBase
{
    private readonly AppDbContext _dbContext;

    public BalanceController(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Отримати поточний баланс авторизованого користувача
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetBalance()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new { message = "Некоректний ідентифікатор користувача в токені." });
        }

        var user = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id,
                u.Balance
            })
            .FirstOrDefaultAsync();

        if (user is null)
        {
            return NotFound(new { message = "Користувача не знайдено." });
        }

        return Ok(new
        {
            userId = user.Id,
            balance = user.Balance,
            currency = "UAH"
        });
    }
}