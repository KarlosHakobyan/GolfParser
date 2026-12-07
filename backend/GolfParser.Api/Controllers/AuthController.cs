using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GolfParser.Api.Data;
using GolfParser.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GolfParser.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(
    GolfDbContext db,
    IPasswordHasher<AppUser> passwordHasher,
    IConfiguration configuration) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var username = request.Username.Trim();
        var user = await db.Users.SingleOrDefaultAsync(x => x.Username == username);
        if (user is null || !user.IsActive)
            return Unauthorized(new { message = "Invalid username or password." });

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Invalid username or password." });

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        var token = CreateToken(user);
        await db.SaveChangesAsync();

        return Ok(new
        {
            accessToken = token,
            tokenType = "Bearer",
            expiresIn = 8 * 60 * 60,
            user = new { user.Id, user.Username, user.Role }
        });
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        id = User.FindFirstValue(ClaimTypes.NameIdentifier),
        username = User.Identity?.Name,
        role = User.FindFirstValue(ClaimTypes.Role)
    });

    // No public registration: only an authenticated administrator can create accounts.
    [Authorize(Roles = "Admin")]
    [HttpPost("users")]
    public async Task<IActionResult> CreateUser(CreateUserRequest request)
    {
        var username = request.Username.Trim();
        if (username.Length is < 3 or > 100)
            return BadRequest(new { message = "Username must contain between 3 and 100 characters." });
        if (request.Password.Length < 12)
            return BadRequest(new { message = "Password must contain at least 12 characters." });
        if (request.Role is not ("Admin" or "User"))
            return BadRequest(new { message = "Role must be Admin or User." });
        if (await db.Users.AnyAsync(x => x.Username == username))
            return Conflict(new { message = "Username already exists." });

        var user = new AppUser { Username = username, Role = request.Role, IsActive = true };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return Created($"/api/auth/users/{user.Id}", new { user.Id, user.Username, user.Role, user.IsActive });
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers() =>
        Ok(await db.Users.OrderBy(x => x.Username)
            .Select(x => new { x.Id, x.Username, x.Role, x.IsActive, x.CreatedAtUtc }).ToListAsync());

    [Authorize(Roles = "Admin")]
    [HttpPatch("users/{id:int}/active")]
    public async Task<IActionResult> SetUserActive(int id, SetUserActiveRequest request)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Id.ToString() == User.FindFirstValue(ClaimTypes.NameIdentifier) && !request.IsActive)
            return BadRequest(new { message = "You cannot deactivate your own account." });
        user.IsActive = request.IsActive;
        await db.SaveChangesAsync();
        return Ok(new { user.Id, user.Username, user.IsActive });
    }

    private string CreateToken(AppUser user)
    {
        var jwt = configuration.GetSection("Auth:Jwt");
        var key = jwt["SigningKey"] ?? throw new InvalidOperationException("Auth:Jwt:SigningKey is not configured.");
        if (Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Auth:Jwt:SigningKey must be at least 32 bytes.");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: jwt["Issuer"] ?? "GolfParser",
            audience: jwt["Audience"] ?? "GolfParser.Client",
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public record LoginRequest(string Username, string Password);
public record CreateUserRequest(string Username, string Password, string Role = "User");
public record SetUserActiveRequest(bool IsActive);
