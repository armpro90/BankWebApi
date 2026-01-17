using Bank.Api.Data;
using Bank.Api.Domain;
using Bank.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Bank.Api.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize]
public class AccountsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AccountsController(AppDbContext db)
    {
        _db = db;
    }

    private Guid GetUserId()
    {
        var id =
            User.FindFirstValue(ClaimTypes.NameIdentifier) ??
            User.FindFirstValue(JwtRegisteredClaimNames.Sub) ??
            User.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(id))
            throw new UnauthorizedAccessException("Missing user id in token.");

        return Guid.Parse(id);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateAccountDto dto)
    {
        var iban = (dto.Iban ?? "").Trim();
        if (iban.Length < 8) return BadRequest("Invalid IBAN.");

        var uid = GetUserId();

        var exists = await _db.Accounts.AnyAsync(a => a.Iban == iban);
        if (exists) return BadRequest("IBAN already exists.");

        var account = new BankAccount
        {
            UserId = uid,
            Iban = iban,
            BalanceCents = 0
        };

        _db.Accounts.Add(account);
        await _db.SaveChangesAsync();

        return Ok(new { account.Id, account.Iban, account.BalanceCents });
    }

    [HttpGet("mine")]
    public async Task<IActionResult> Mine()
    {
        var uid = GetUserId();

        var accounts = await _db.Accounts
            .Where(a => a.UserId == uid)
            .Select(a => new { a.Id, a.Iban, a.BalanceCents, a.CreatedAtUtc })
            .ToListAsync();

        return Ok(accounts);
    }
}
