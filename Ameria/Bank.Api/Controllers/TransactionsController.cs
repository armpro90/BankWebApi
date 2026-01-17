using Bank.Api.Data;
using Bank.Api.Domain;
using Bank.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;

namespace Bank.Api.Controllers;

[ApiController]
[Route("api/banking")]
[Authorize]
public class TransactionsController : ControllerBase
{
    private readonly AppDbContext _db;

    public TransactionsController(AppDbContext db)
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


    //Deposit-i u Withdraw-i hamar erevi lockera petq
    [HttpPost("{iban}/deposit")]
    public async Task<IActionResult> Deposit(string iban, DepositDto dto)
    {
        if (dto.AmountCents <= 0) return BadRequest("Amount must be positive.");

        var uid = GetUserId();
        var acc = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == iban && a.UserId == uid);
        if (acc is null) return NotFound("Account not found.");

        acc.BalanceCents += dto.AmountCents;

        _db.Transactions.Add(new AccountTransaction
        {
            AccountId = acc.Id,
            Type = TxType.Deposit,
            AmountCents = dto.AmountCents,
            Description = dto.Description ?? "Deposit"
        });

        await _db.SaveChangesAsync();
        return Ok(new { acc.Iban, acc.BalanceCents });
    }

    [HttpPost("{iban}/withdraw")]
    public async Task<IActionResult> Withdraw(string iban, WithdrawDto dto)
    {
        if (dto.AmountCents <= 0) return BadRequest("Amount must be positive.");

        var uid = GetUserId();
        var acc = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == iban && a.UserId == uid);
        if (acc is null) return NotFound("Account not found.");

        if (acc.BalanceCents < dto.AmountCents) return BadRequest("Insufficient funds.");

        acc.BalanceCents -= dto.AmountCents;

        _db.Transactions.Add(new AccountTransaction
        {
            AccountId = acc.Id,
            Type = TxType.Withdraw,
            AmountCents = -dto.AmountCents,
            Description = dto.Description ?? "Withdraw"
        });

        await _db.SaveChangesAsync();
        return Ok(new { acc.Iban, acc.BalanceCents });
    }

    [HttpPost("{fromIban}/transfer")]
    public async Task<IActionResult> Transfer(
        string fromIban,
        TransferDto dto,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey
    )
    {
        
        //senc validationner-i hamar karas nayes fluent validation package@ 
        if (dto.AmountCents <= 0)
            return BadRequest("Amount must be positive.");

        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length < 10)
            return BadRequest("Invalid Idempotency-Key.");

        var toIban = (dto.ToIban ?? "").Trim();
        if (string.IsNullOrWhiteSpace(toIban))
            return BadRequest("ToIban is required.");

        if (string.Equals(fromIban, toIban, StringComparison.OrdinalIgnoreCase))
            return BadRequest("Cannot transfer to same account.");

        var uid = GetUserId();

        // 🔁 Check idempotency
        var existing = await _db.IdempotencyRecords
            .FirstOrDefaultAsync(x => x.UserId == uid && x.Key == idempotencyKey);

        if (existing is not null)
        {
            var obj = System.Text.Json.JsonSerializer.Deserialize<object>(existing.ResponseJson);
            return StatusCode(existing.StatusCode, obj);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var from = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == fromIban && a.UserId == uid);
        if (from is null) return NotFound("From account not found.");

        var to = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == toIban);
        if (to is null) return NotFound("To account not found.");

        if (from.BalanceCents < dto.AmountCents)
            return BadRequest("Insufficient funds.");

        from.BalanceCents -= dto.AmountCents;
        to.BalanceCents += dto.AmountCents;

        var corr = Guid.NewGuid();

        var responseObj = new
        {
            CorrelationId = corr,
            From = new { from.Iban, from.BalanceCents },
            To = new { to.Iban, to.BalanceCents }
        };

        _db.Transactions.AddRange(
            new AccountTransaction
            {
                AccountId = from.Id,
                Type = TxType.TransferOut,
                AmountCents = -dto.AmountCents,
                Description = dto.Description ?? $"Transfer to {to.Iban}",
                CorrelationId = corr
            },
            new AccountTransaction
            {
                AccountId = to.Id,
                Type = TxType.TransferIn,
                AmountCents = dto.AmountCents,
                Description = dto.Description ?? $"Transfer from {from.Iban}",
                CorrelationId = corr
            }
        );
        
        //esi chem jogum inchi hamara 
        _db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            UserId = uid,
            Key = idempotencyKey,
            StatusCode = 200,  //use enums 
            ResponseJson = System.Text.Json.JsonSerializer.Serialize(responseObj)
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(responseObj);
    }

    [HttpGet("{iban}/transactions")]
    public async Task<IActionResult> List(string iban)
    {
        var uid = GetUserId();

        var acc = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == iban && a.UserId == uid);
        if (acc is null) return NotFound("Account not found.");

        var list = await _db.Transactions
            .Where(t => t.AccountId == acc.Id)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => new { t.Id, t.Type, t.AmountCents, t.Description, t.CorrelationId, t.CreatedAtUtc })
            .ToListAsync();
        
            //stexel response model sarqi, imast chuni anonymous type het tal@
        return Ok(list);
    }

    //mi hat generic pagination request model sarqi u generic paginated response model
    [HttpGet("{iban}/statement")]
    public async Task<IActionResult> Statement(
        string iban,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50
    )
    {
        var uid = GetUserId();

        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 200) pageSize = 200;

        var acc = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == iban && a.UserId == uid);
        if (acc is null) return NotFound("Account not found.");

        var q = _db.Transactions.Where(t => t.AccountId == acc.Id);

        if (from is not null)
            q = q.Where(t => t.CreatedAtUtc >= DateTime.SpecifyKind(from.Value, DateTimeKind.Utc));

        if (to is not null)
            q = q.Where(t => t.CreatedAtUtc <= DateTime.SpecifyKind(to.Value, DateTimeKind.Utc));

        var total = await q.CountAsync();

        var items = await q
            .OrderByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.Id,
                t.Type,
                t.AmountCents,
                t.Description,
                t.CorrelationId,
                t.CreatedAtUtc
            })
            .ToListAsync();

        return Ok(new
        {
            iban = acc.Iban,
            page,
            pageSize,
            total,
            items
        });
    }
}