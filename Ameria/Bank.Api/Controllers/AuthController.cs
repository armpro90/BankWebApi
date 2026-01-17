using Bank.Api.Data;
using Bank.Api.Domain;
using Bank.Api.Dtos;
using Bank.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;

namespace Bank.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{ 
    private readonly AppDbContext _db;
    private readonly JwtTokenService _jwt;
    private readonly RefreshTokenService _refresh;

    public AuthController(AppDbContext db, JwtTokenService jwt, RefreshTokenService refresh)
    {
        _db = db;
        _jwt = jwt;
        _refresh = refresh;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        //check is email valid format
        var email = (dto.Email ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email)) return BadRequest("Email is required.");
        if (string.IsNullOrWhiteSpace(dto.Password)) return BadRequest("Password is required.");
        if (dto.Password.Length < 6) return BadRequest("Password must be at least 6 characters.");

        var exists = await _db.Users.AnyAsync(x => x.Email == email);
        if (exists) return BadRequest("Email already exists.");

        var user = new User
        {
            Email = email,
            PasswordHash = PasswordHasher.Hash(dto.Password)
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        //stex sxala ashxatelu, user.id misht 0-ya het talu
        //hamer stex petq chi inch vor data het tal, @st restfull-i petqa prosto Ok het tas
        return Ok(new { user.Id, user.Email });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var email = (dto.Email ?? "").Trim().ToLowerInvariant();

        //mist ogtacorci CancellationToken vorpes param
        var user = await _db.Users.FirstOrDefaultAsync(x => x.Email == email); 
        if (user is null) return Unauthorized("Invalid credentials.");

        if (!PasswordHasher.Verify(dto.Password, user.PasswordHash))
            return Unauthorized("Invalid credentials.");

        var accessToken = _jwt.CreateToken(user.Id, user.Email);
        var refreshToken = _refresh.GenerateRawToken();

        // refresh token lives 14 days
        await _refresh.StoreAsync(user.Id, refreshToken, TimeSpan.FromDays(14));

        // xi ches sareqel response modelner? bolor texerum anonymous objectner es het talis
        return Ok(new
        {
            accessToken,
            refreshToken
        });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(Dtos.RefreshDto dto)
    {
        // 1) достаем userId из accessToken (даже если он истек)
        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(dto.AccessToken);

        var sub = jwt.Subject; // это "sub"
        if (string.IsNullOrWhiteSpace(sub))
            return Unauthorized("Invalid access token.");

        var userId = Guid.Parse(sub);

        // 2) проверяем refresh token в БД
        var stored = await _refresh.FindActiveAsync(userId, dto.RefreshToken);
        if (stored is null)
            return Unauthorized("Invalid refresh token.");

        // 3) ротация refresh: старый отзываем, выдаем новый
        await _refresh.RevokeAsync(stored);

        var user = await _db.Users.FirstAsync(x => x.Id == userId);

        var newAccess = _jwt.CreateToken(user.Id, user.Email);
        var newRefresh = _refresh.GenerateRawToken();
        await _refresh.StoreAsync(user.Id, newRefresh, TimeSpan.FromDays(14));

        return Ok(new { accessToken = newAccess, refreshToken = newRefresh });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RefreshToken))
            return BadRequest("Refresh token is required.");

        // We don't even need access token here
        var hash = _refresh.HashToken(dto.RefreshToken);

        var token = await _db.RefreshTokens
            .FirstOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAtUtc == null);

        if (token is null)
            return Ok(); // already logged out → idempotent

        await _refresh.RevokeAsync(token);

        return Ok();
    }


}
