using Bank.Api.Data;
using Bank.Api.Domain;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace Bank.Api.Services;

public class RefreshTokenService
{
    private readonly AppDbContext _db;

    public RefreshTokenService(AppDbContext db)
    {
        _db = db;
    }

    public string GenerateRawToken()
    {
        // 32 bytes => 256 bits
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes);
    }

    public string HashToken(string rawToken)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToBase64String(bytes);
    }

    public async Task StoreAsync(Guid userId, string rawToken, TimeSpan lifetime)
    {
        var hash = HashToken(rawToken);

        var entity = new RefreshToken
        {
            UserId = userId,
            TokenHash = hash,
            ExpiresAtUtc = DateTime.UtcNow.Add(lifetime)
        };

        _db.RefreshTokens.Add(entity);
        await _db.SaveChangesAsync();
    }

    public async Task<RefreshToken?> FindActiveAsync(Guid userId, string rawToken)
    {
        var hash = HashToken(rawToken);

        return await _db.RefreshTokens
            .FirstOrDefaultAsync(x =>
                x.UserId == userId &&
                x.TokenHash == hash &&
                x.RevokedAtUtc == null &&
                x.ExpiresAtUtc > DateTime.UtcNow
            );
    }

    public async Task RevokeAsync(RefreshToken token)
    {
        token.RevokedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}
