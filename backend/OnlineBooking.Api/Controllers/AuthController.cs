using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Registration and authentication endpoints of the platform.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;

    public AuthController(AppDbContext db, IPasswordHasher passwordHasher, ITokenService tokenService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
    }

    /// <summary>
    /// Registers a new account. The e-mail must not be registered yet, the password is stored
    /// only as a bcrypt hash, and the requested role (Guest or Owner) is assigned to the account.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/auth/register
    ///     {
    ///       "name": "Illia Kostiuk",
    ///       "email": "illia@example.com",
    ///       "password": "Password123!",
    ///       "role": "Owner"
    ///     }
    ///
    /// The <c>role</c> field is optional and defaults to <c>Guest</c>.
    /// </remarks>
    /// <param name="request">Registration payload.</param>
    /// <returns>The created account without any password material.</returns>
    /// <response code="201">The account was created.</response>
    /// <response code="400">The payload is invalid; validation errors are returned per field.</response>
    /// <response code="409">The e-mail address is already registered.</response>
    [HttpPost("register")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> Register(RegisterRequest request)
    {
        // E-mail addresses identify accounts: they are stored lower-cased.
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _db.Users.AnyAsync(user => user.Email == email))
        {
            return Conflict(ErrorResponseExtensions.Plain("This email is already registered."));
        }

        var role = string.IsNullOrWhiteSpace(request.Role)
            ? Roles.Default
            : Roles.Normalize(request.Role)!;

        var user = new AppUser
        {
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = role,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToResponse(user));
    }

    /// <summary>
    /// Authenticates an existing account. On success a JWT token, its lifetime and the
    /// authenticated user (including the role) are returned.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/auth/login
    ///     {
    ///       "email": "illia@example.com",
    ///       "password": "Password123!"
    ///     }
    /// </remarks>
    /// <param name="request">Login payload.</param>
    /// <returns>Token and user information for valid credentials.</returns>
    /// <response code="200">Authentication succeeded.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="401">The credentials are invalid.</response>
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.SingleOrDefaultAsync(existing => existing.Email == email);

        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(ErrorResponseExtensions.Plain("Invalid email or password."));
        }

        var token = _tokenService.CreateToken(user);
        return Ok(new AuthResponse(token, _tokenService.ExpiresInMinutes, ToResponse(user)));
    }

    /// <summary>
    /// Returns the account of the authenticated user; used by clients to restore a session
    /// from a stored token.
    /// </summary>
    /// <returns>The authenticated account.</returns>
    /// <response code="200">The authenticated account.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserResponse>> GetMe()
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized(ErrorResponseExtensions.Plain("Invalid authentication token."));
        }

        var user = await _db.Users.FindAsync(userId.Value);
        if (user is null)
        {
            return Unauthorized(ErrorResponseExtensions.Plain("Invalid authentication token."));
        }

        return Ok(ToResponse(user));
    }

    private int? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : null;
    }

    internal static UserResponse ToResponse(AppUser user) =>
        new(user.Id, user.Name, user.Email, user.Role, user.CreatedAt);
}
