using Google.Apis.Auth;
using Npgsql;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.DTOs;
using Startup_IELTS.Models;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using YourNamespace.Helpers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly StartupIeltsContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthController> _logger;

    public AuthController(StartupIeltsContext db, IConfiguration config, ILogger<AuthController> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        // Lấy userId từ JWT
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
            return Unauthorized();

        Guid userId = Guid.Parse(userIdClaim.Value);

        var user = await _db.Users
            .Include(u => u.Role)
            .Where(u => u.Id == userId && u.IsActive != false && u.Role != null)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FullName,
                Role = u.Role.Name
            })
            .FirstOrDefaultAsync();

        if (user == null)
            return Unauthorized();

        return Ok(user);
    }
    [AllowAnonymous]
    [HttpPost("login")]
    public IActionResult Login(LoginDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Email) || dto.Email.Length > 100 || string.IsNullOrEmpty(dto.Password) ||
            dto.Password.Length > 256 || dto.Password.Contains('\0'))
            return Unauthorized();
        try
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            var user = _db.Users
                .Include(u => u.Role)
                .FirstOrDefault(u => u.Email.ToLower() == email);
            if (user is null || user.IsActive == false) return Unauthorized();

            if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
                return Unauthorized();

            return CreateSession(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Password sign-in failed.");
            return StatusCode(500, new { message = "Sign-in failed." });
        }
        
    }
    [AllowAnonymous]
    [HttpPost("register")]
    public IActionResult Register(RegisterDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Email) || dto.Email.Length > 100 ||
            !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(dto.Email.Trim()) ||
            string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Length > 100 || dto.Name.Contains('\0') ||
            string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Contains('\0') ||
            System.Text.Encoding.UTF8.GetByteCount(dto.Password) > 72)
            return BadRequest(new { message = "Invalid registration details." });   
        try
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            if (_db.Users.Any(x => x.Email.ToLower() == email))
                return BadRequest("Email already in use.");
            var studentRole = _db.Roles.SingleOrDefault(role => role.Name.ToLower() == "student");
            if (studentRole is null) return StatusCode(503, new { message = "Student role is unavailable." });
            var user = new User
            {
                FullName = dto.Name.Trim(),
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                RoleId = studentRole.Id
            };
            _db.Users.Add(user);
            _db.SaveChanges();
            return Ok(new { status = true, message = "Đăng ký thành công" });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException postgres &&
            postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
            postgres.ConstraintName is "users_email_key" or "users_lower_email_key")
        {
            return BadRequest("Email already in use.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Student registration failed.");
            return StatusCode(500, new { message = "Registration could not be completed." });
        }
        
    }
    

    [HttpPost("google-login")]
    public async Task<IActionResult> GoogleLogin(GoogleLoginDto dto, CancellationToken cancellationToken)
    {
        var clientId = _config["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return StatusCode(503, new { message = "Google sign-in is unavailable." });

        GoogleJsonWebSignature.Payload identity;
        try
        {
            identity = await GoogleJsonWebSignature.ValidateAsync(dto.IdToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = new[] { clientId } });
        }
        catch (InvalidJwtException)
        {
            return Unauthorized(new { message = "Invalid or expired Google credential." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(503, new { message = "Google could not be reached. Try again." });
        }

        if (!identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Email) ||
            identity.Email.Length > 100 || string.IsNullOrWhiteSpace(identity.Subject) ||
            identity.Subject.Length > 255)
            return Unauthorized(new { message = "Google did not provide a verified email." });

        var links = _db.Set<GoogleIdentity>();
        var linked = await links.Include(link => link.User).ThenInclude(user => user.Role)
            .SingleOrDefaultAsync(link => link.Subject == identity.Subject, cancellationToken);
        if (linked is not null)
            return CreateSession(linked.User);

        var email = identity.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.Include(account => account.Role)
            .SingleOrDefaultAsync(account => account.Email.ToLower() == email, cancellationToken);
        if (user is not null)
        {
            if (user.IsActive == false || user.Role is null)
                return Unauthorized();
            if (string.IsNullOrEmpty(dto.Password))
                return Conflict(new { code = "account_link_required", message = "Confirm your existing account password to link Google." });
            if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
                return Unauthorized(new { message = "Incorrect account password." });
            if (await links.AnyAsync(link => link.UserId == user.Id, cancellationToken))
                return Conflict(new { message = "This account already has a Google sign-in linked." });
        }
        else
        {
            if (!string.IsNullOrEmpty(dto.Password))
                return Conflict(new { message = "The account changed. Restart Google sign-in." });

            var studentRole = await _db.Roles.SingleOrDefaultAsync(role => role.Name == "Student", cancellationToken);
            if (studentRole is null)
                return StatusCode(503, new { message = "Student role is unavailable." });

            var name = string.IsNullOrWhiteSpace(identity.Name) ? email : identity.Name.Trim();
            user = new User
            {
                Id = Guid.NewGuid(),
                FullName = name.Length > 100 ? name[..100] : name,
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(32))),
                IsActive = true,
                Role = studentRole
            };
            _db.Users.Add(user);
        }

        links.Add(new GoogleIdentity { Subject = identity.Subject, User = user });
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new { message = "The account changed. Restart Google sign-in." });
        }

        return CreateSession(user);
    }

    private IActionResult CreateSession(User user)
    {
        if (user.IsActive == false || user.Role is null)
            return Unauthorized();

        return Ok(new
        {
            status = true,
            token = JwtHelper.GenerateToken(user, _config),
            user = new { id = user.Id, fullname = user.FullName, email = user.Email, role = user.Role.Name }
        });
    }

}
