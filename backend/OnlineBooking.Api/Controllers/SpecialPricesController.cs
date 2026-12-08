using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Owner operations on the special prices of a house: create, list, update and remove
/// date-range prices that override the base price.
/// </summary>
[ApiController]
[Route("api/houses/{houseId:int}/special-prices")]
[Produces("application/json")]
public class SpecialPricesController : ControllerBase
{
    private readonly AppDbContext _db;

    public SpecialPricesController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Creates a special price for a date range of a house. The range must not overlap
    /// existing special prices of the same house so that one effective price exists per date.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="request">Range and price.</param>
    /// <returns>The created special price.</returns>
    /// <response code="201">The special price was created.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house with the given id exists.</response>
    /// <response code="409">The requested range overlaps an existing special price.</response>
    [HttpPost]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(SpecialPriceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SpecialPriceResponse>> Create(int houseId, CreateSpecialPriceRequest request)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its special prices."));
        }

        var specialPrice = new SpecialPrice
        {
            HouseId = house.Id,
            StartDate = request.StartDate!.Value,
            EndDate = request.EndDate!.Value,
            Price = request.Price!.Value,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        if (await HasOverlapAsync(houseId, specialPrice))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "The requested date range overlaps an existing special price of this house."));
        }

        _db.SpecialPrices.Add(specialPrice);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToResponse(specialPrice, house.Currency));
    }

    /// <summary>
    /// Lists the special prices of a house. Only the owner of the house may see the full
    /// management view of its pricing.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <returns>All special prices of the house.</returns>
    /// <response code="200">The special prices of the house (empty when none exist).</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(IReadOnlyList<SpecialPriceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SpecialPriceResponse>>> List(int houseId)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its special prices."));
        }

        var prices = await _db.SpecialPrices
            .Where(specialPrice => specialPrice.HouseId == houseId)
            .OrderBy(specialPrice => specialPrice.StartDate)
            .ToListAsync();

        return Ok(prices.Select(specialPrice => ToResponse(specialPrice, house.Currency)).ToList());
    }

    /// <summary>
    /// Updates an existing special price (range and price). The new range must not overlap
    /// other special prices of the same house.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="id">Id of the special price.</param>
    /// <param name="request">New range and price.</param>
    /// <returns>The updated special price.</returns>
    /// <response code="200">The special price was updated.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house or special price with the given id exists.</response>
    /// <response code="409">The requested range overlaps an existing special price.</response>
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(SpecialPriceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SpecialPriceResponse>> Update(int houseId, int id, UpdateSpecialPriceRequest request)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its special prices."));
        }

        var specialPrice = await _db.SpecialPrices.FirstOrDefaultAsync(existing =>
            existing.Id == id && existing.HouseId == houseId);
        if (specialPrice is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Special price not found."));
        }

        specialPrice.StartDate = request.StartDate!.Value;
        specialPrice.EndDate = request.EndDate!.Value;
        specialPrice.Price = request.Price!.Value;
        specialPrice.UpdatedAt = DateTime.UtcNow;

        if (await HasOverlapAsync(houseId, specialPrice, excludeId: specialPrice.Id))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "The requested date range overlaps an existing special price of this house."));
        }

        await _db.SaveChangesAsync();
        return Ok(ToResponse(specialPrice, house.Currency));
    }

    /// <summary>
    /// Removes a special price; the covered dates fall back to the base price.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="id">Id of the special price.</param>
    /// <returns>No content on success.</returns>
    /// <response code="204">The special price was removed.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house or special price with the given id exists.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int houseId, int id)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its special prices."));
        }

        var specialPrice = await _db.SpecialPrices.FirstOrDefaultAsync(existing =>
            existing.Id == id && existing.HouseId == houseId);
        if (specialPrice is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Special price not found."));
        }

        _db.SpecialPrices.Remove(specialPrice);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// Checks whether the given range overlaps any existing special price of the house
    /// (optionally excluding one entry, used when updating that entry).
    /// </summary>
    private async Task<bool> HasOverlapAsync(int houseId, SpecialPrice candidate, int? excludeId = null)
    {
        return await _db.SpecialPrices
            .Where(existing => existing.HouseId == houseId)
            .Where(existing => excludeId == null || existing.Id != excludeId)
            .AnyAsync(existing =>
                existing.StartDate <= candidate.EndDate &&
                existing.EndDate >= candidate.StartDate);
    }

    internal static SpecialPriceResponse ToResponse(SpecialPrice specialPrice, string currency) =>
        new(specialPrice.Id, specialPrice.HouseId, specialPrice.StartDate, specialPrice.EndDate,
            specialPrice.Price, currency, specialPrice.CreatedAt, specialPrice.UpdatedAt);
}
