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
}
