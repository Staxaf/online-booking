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
/// Endpoints for managing promo codes. Every operation is restricted to administrator
/// accounts; codes referenced by bookings cannot be deleted and must be deactivated instead.
/// </summary>
[ApiController]
[Route("api/promo-codes")]
[Produces("application/json")]
public class PromoCodesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPromoCodeValidator _promoCodeValidator;

    public PromoCodesController(AppDbContext db, IPromoCodeValidator promoCodeValidator)
    {
        _db = db;
        _promoCodeValidator = promoCodeValidator;
    }

    /// <summary>
    /// Validates a promo code for the authenticated user without consuming it: the code
    /// must exist, be active, be within its validity period and have usage left overall and
    /// for this user. On success the discount type and value are returned so the client can
    /// preview the discount before booking; on failure the reason is stated clearly.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/promo-codes/validate
    ///     {
    ///       "code": "SUMMER10"
    ///     }
    /// </remarks>
    /// <param name="request">The promo code string.</param>
    /// <returns>The discount details when the code is usable, or the failure reason.</returns>
    /// <response code="200">The code is usable; its discount type and value are returned.</response>
    /// <response code="400">The code is inactive, expired, not started yet or its usage limit is reached.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="404">No promo code with this string exists.</response>
    [HttpPost("validate")]
    [Authorize]
    [ProducesResponseType(typeof(PromoCodeValidationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PromoCodeValidationResponse>> Validate(ValidatePromoCodeRequest request)
    {
        var userId = User.GetUserId();
        var result = await _promoCodeValidator.ValidateAsync(request.Code!, userId);

        if (!result.IsValid)
        {
            return result.Failure == PromoCodeValidationFailure.NotFound
                ? NotFound(ErrorResponseExtensions.Plain(result.Message))
                : BadRequest(ErrorResponseExtensions.Plain(result.Message));
        }

        var promoCode = result.PromoCode!;
        return Ok(new PromoCodeValidationResponse(
            promoCode.Code,
            promoCode.DiscountType,
            promoCode.DiscountValue));
    }

    /// <summary>
    /// Creates a promo code. The code string is stored upper-cased and must be unique; the
    /// discount value must fit its type (a percentage is at most 100), and the validity
    /// period must be ordered.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/promo-codes
    ///     {
    ///       "code": "SUMMER10",
    ///       "discountType": "Percentage",
    ///       "discountValue": 10,
    ///       "validFrom": "2027-06-01",
    ///       "validTo": "2027-08-31",
    ///       "maxUsageCount": 500,
    ///       "maxUsagePerUser": 1
    ///     }
    /// </remarks>
    /// <param name="request">The promo code definition.</param>
    /// <returns>The stored promo code.</returns>
    /// <response code="201">The promo code was created and is available for validation and booking usage.</response>
    /// <response code="400">The definition is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not an administrator.</response>
    /// <response code="409">A promo code with the same code string already exists.</response>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(PromoCodeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PromoCodeResponse>> Create(CreatePromoCodeRequest request)
    {
        var (promoCode, error) = BuildPromoCode(
            request.Code,
            request.DiscountType,
            request.DiscountValue,
            request.ValidFrom,
            request.ValidTo,
            request.MaxUsageCount,
            request.MaxUsagePerUser,
            request.IsActive ?? true);
        if (error is not null)
        {
            return error;
        }

        if (await _db.PromoCodes.AnyAsync(existing => existing.Code == promoCode!.Code))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "A promo code with this code already exists."));
        }

        _db.PromoCodes.Add(promoCode!);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToResponse(promoCode!));
    }

    /// <summary>
    /// Returns all promo codes, newest first, with their full definitions. Only
    /// administrators can list the codes. Supports pagination.
    /// </summary>
    /// <param name="query">Optional pagination parameters.</param>
    /// <returns>A page of promo codes with pagination information.</returns>
    /// <response code="200">The promo codes; empty when none exist.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not an administrator.</response>
    [HttpGet]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(PagedResponse<PromoCodeResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<PromoCodeResponse>>> GetAll([FromQuery] PaginationQuery query)
    {
        var (page, pageSize) = query.Normalize();

        var promoCodes = _db.PromoCodes
            .OrderByDescending(promoCode => promoCode.CreatedAt)
            .ThenByDescending(promoCode => promoCode.Id);

        var totalItems = await promoCodes.CountAsync();

        var items = await promoCodes
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return Ok(new PagedResponse<PromoCodeResponse>(
            items.Select(ToResponse).ToList(), page, pageSize, totalItems, totalPages));
    }

    /// <summary>
    /// Replaces the definition of a promo code (code string, discount, validity period,
    /// usage limits, active status). Only administrators can update codes.
    /// </summary>
    /// <param name="id">Id of the promo code.</param>
    /// <param name="request">The new promo code definition.</param>
    /// <returns>The updated promo code.</returns>
    /// <response code="200">The promo code was updated.</response>
    /// <response code="400">The definition is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not an administrator.</response>
    /// <response code="404">No promo code with the given id exists.</response>
    /// <response code="409">Another promo code with the same code string already exists.</response>
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(PromoCodeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PromoCodeResponse>> Update(int id, UpdatePromoCodeRequest request)
    {
        var promoCode = await _db.PromoCodes.FindAsync(id);
        if (promoCode is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Promo code not found."));
        }

        var (updated, error) = BuildPromoCode(
            request.Code,
            request.DiscountType,
            request.DiscountValue,
            request.ValidFrom,
            request.ValidTo,
            request.MaxUsageCount,
            request.MaxUsagePerUser,
            request.IsActive!.Value);
        if (error is not null)
        {
            return error;
        }

        if (await _db.PromoCodes.AnyAsync(existing => existing.Id != id && existing.Code == updated!.Code))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "A promo code with this code already exists."));
        }

        promoCode.Code = updated!.Code;
        promoCode.DiscountType = updated.DiscountType;
        promoCode.DiscountValue = updated.DiscountValue;
        promoCode.ValidFrom = updated.ValidFrom;
        promoCode.ValidTo = updated.ValidTo;
        promoCode.MaxUsageCount = updated.MaxUsageCount;
        promoCode.MaxUsagePerUser = updated.MaxUsagePerUser;
        promoCode.IsActive = updated.IsActive;
        promoCode.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(ToResponse(promoCode));
    }

    /// <summary>
    /// Deactivates a promo code: the code stays stored with its history but can no longer be
    /// used. Deactivation is the supported way to retire a code that is referenced by
    /// bookings. Only administrators can deactivate codes.
    /// </summary>
    /// <param name="id">Id of the promo code.</param>
    /// <returns>The deactivated promo code.</returns>
    /// <response code="200">The promo code was deactivated.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not an administrator.</response>
    /// <response code="404">No promo code with the given id exists.</response>
    [HttpPost("{id:int}/deactivate")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(PromoCodeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PromoCodeResponse>> Deactivate(int id)
    {
        var promoCode = await _db.PromoCodes.FindAsync(id);
        if (promoCode is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Promo code not found."));
        }

        promoCode.IsActive = false;
        promoCode.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(ToResponse(promoCode));
    }

    /// <summary>
    /// Deletes a promo code that no booking references. Codes that were used by bookings
    /// cannot be deleted — their usage history must stay intact — and are rejected with a
    /// pointer to deactivation instead.
    /// </summary>
    /// <param name="id">Id of the promo code.</param>
    /// <returns>No content on success.</returns>
    /// <response code="204">The promo code was deleted.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not an administrator.</response>
    /// <response code="404">No promo code with the given id exists.</response>
    /// <response code="409">The promo code is referenced by bookings and cannot be deleted.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        var promoCode = await _db.PromoCodes.FindAsync(id);
        if (promoCode is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Promo code not found."));
        }

        // Bookings keep the code they were created with — by reference or by its string —
        // so a code that any booking references must be deactivated instead of deleted.
        if (await _db.Bookings.AnyAsync(booking =>
                booking.PromoCodeId == promoCode.Id || booking.PromoCode == promoCode.Code))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "The promo code is used by bookings and cannot be deleted; deactivate it instead."));
        }

        _db.PromoCodes.Remove(promoCode);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// Maps a create or update payload to the stored representation, applying the shared
    /// normalization: the code is trimmed and upper-cased and the discount type is
    /// canonical. Returns an error result when the discount type is unknown.
    /// </summary>
    private static (PromoCode? PromoCode, ActionResult? Error) BuildPromoCode(
        string? code,
        string? discountType,
        decimal? discountValue,
        DateOnly? validFrom,
        DateOnly? validTo,
        int? maxUsageCount,
        int? maxUsagePerUser,
        bool isActive)
    {
        var normalizedType = PromoDiscountType.Normalize(discountType);
        if (normalizedType is null)
        {
            return (null, new BadRequestObjectResult(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["discountType"] = [$"Discount type must be one of: {string.Join(", ", PromoDiscountType.All)}."],
            })));
        }

        var promoCode = new PromoCode
        {
            Code = code!.Trim().ToUpperInvariant(),
            DiscountType = normalizedType,
            DiscountValue = discountValue!.Value,
            ValidFrom = validFrom!.Value,
            ValidTo = validTo!.Value,
            MaxUsageCount = maxUsageCount!.Value,
            MaxUsagePerUser = maxUsagePerUser,
            IsActive = isActive,
        };

        return (promoCode, null);
    }

    private static PromoCodeResponse ToResponse(PromoCode promoCode) =>
        new(promoCode.Id,
            promoCode.Code,
            promoCode.DiscountType,
            promoCode.DiscountValue,
            promoCode.ValidFrom,
            promoCode.ValidTo,
            promoCode.MaxUsageCount,
            promoCode.MaxUsagePerUser,
            promoCode.IsActive,
            promoCode.CreatedAt,
            promoCode.UpdatedAt);
}
