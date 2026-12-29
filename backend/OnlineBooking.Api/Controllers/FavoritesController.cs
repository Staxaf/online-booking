using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Endpoints for managing the favorite houses of the authenticated user.
/// </summary>
[ApiController]
[Route("api/favorites")]
[Produces("application/json")]
public class FavoritesController : ControllerBase
{
    private readonly AppDbContext _db;

    public FavoritesController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Adds a house to the favorites of the authenticated user. The house must exist, and a
    /// house that is already in the user's favorites is rejected, so the list never carries
    /// duplicates.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/favorites
    ///     {
    ///       "houseId": 3
    ///     }
    /// </remarks>
    /// <param name="request">The house to save.</param>
    /// <returns>The stored favorite.</returns>
    /// <response code="201">The house was added to the user's favorites.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="404">No house with the given id exists.</response>
    /// <response code="409">The house is already in the user's favorites.</response>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(FavoriteResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FavoriteResponse>> Add(AddFavoriteRequest request)
    {
        var house = await _db.Houses.FindAsync(request.HouseId!.Value);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (await _db.FavoriteHouses.AnyAsync(favorite =>
                favorite.UserId == userId && favorite.HouseId == house.Id))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "This house is already in your favorites."));
        }

        var favorite = new FavoriteHouse
        {
            UserId = userId!.Value,
            HouseId = house.Id,
            CreatedAt = DateTime.UtcNow,
        };

        _db.FavoriteHouses.Add(favorite);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two requests raced for the same house; the unique index kept the promise.
            return Conflict(ErrorResponseExtensions.Plain(
                "This house is already in your favorites."));
        }

        return StatusCode(StatusCodes.Status201Created, new FavoriteResponse(
            favorite.Id,
            favorite.HouseId,
            favorite.CreatedAt));
    }

    /// <summary>
    /// Returns the favorite houses of the authenticated user, most recently saved first,
    /// as house cards with the main information (name, description, capacity, base price
    /// and cover image). Supports pagination; a user without favorites gets an empty list.
    /// </summary>
    /// <param name="query">Optional pagination parameters.</param>
    /// <returns>A page of the user's favorite houses with pagination information.</returns>
    /// <response code="200">The favorite houses of the authenticated user; empty when there are none.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(PagedResponse<HouseResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResponse<HouseResponse>>> GetMine([FromQuery] PaginationQuery query)
    {
        var userId = User.GetUserId();
        var (page, pageSize) = query.Normalize();

        // Only the authenticated user's own favorites, most recently saved first, with a
        // deterministic tiebreaker so pages stay consistent.
        var favorites = _db.FavoriteHouses
            .Where(favorite => favorite.UserId == userId)
            .OrderByDescending(favorite => favorite.CreatedAt)
            .ThenByDescending(favorite => favorite.Id);

        var totalItems = await favorites.CountAsync();

        var pageFavorites = await favorites
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(favorite => favorite.House)
            .ToListAsync();

        // One extra query covers every house of the page instead of a query per house.
        var houseIds = pageFavorites.Select(house => house.Id).ToList();
        var primaryUrls = await _db.HouseImages
            .Where(image => image.IsPrimary && houseIds.Contains(image.HouseId))
            .ToDictionaryAsync(image => image.HouseId, image => image.Url);

        var items = pageFavorites
            .Select(house => new HouseResponse(
                house.Id,
                house.Name,
                house.Description,
                house.Location,
                house.Capacity,
                house.BasePrice,
                house.Currency,
                primaryUrls.GetValueOrDefault(house.Id),
                house.OwnerId,
                house.CreatedAt,
                house.UpdatedAt))
            .ToList();

        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return Ok(new PagedResponse<HouseResponse>(items, page, pageSize, totalItems, totalPages));
    }

    /// <summary>
    /// Removes a house from the favorites of the authenticated user. The favorite is
    /// identified by the house id together with the authenticated user, so users can only
    /// remove their own favorites; removing a house that is not in the list is rejected.
    /// </summary>
    /// <param name="houseId">Id of the house to remove from the favorites.</param>
    /// <returns>No content on success.</returns>
    /// <response code="204">The house was removed from the user's favorites.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="404">The house is not in the user's favorites.</response>
    [HttpDelete("{houseId:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(int houseId)
    {
        var userId = User.GetUserId();

        var favorite = await _db.FavoriteHouses
            .FirstOrDefaultAsync(favorite => favorite.UserId == userId && favorite.HouseId == houseId);
        if (favorite is null)
        {
            return NotFound(ErrorResponseExtensions.Plain(
                "This house is not in your favorites."));
        }

        _db.FavoriteHouses.Remove(favorite);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
