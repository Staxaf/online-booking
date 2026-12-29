using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Endpoints for submitting numerical ratings of houses.
/// </summary>
[ApiController]
[Route("api/houses/{houseId:int}/ratings")]
[Produces("application/json")]
public class RatingsController : ControllerBase
{
    private readonly AppDbContext _db;

    public RatingsController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Submits a numerical rating of a house on behalf of the authenticated guest. The
    /// rating belongs to a completed stay: the referenced booking must be a confirmed
    /// booking of this house created by the same guest whose check-out day has arrived. The
    /// value is a whole number between 1 and 5, and each booking can carry at most one rating.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/houses/1/ratings
    ///     {
    ///       "bookingId": 7,
    ///       "value": 5
    ///     }
    /// </remarks>
    /// <param name="houseId">Id of the rated house.</param>
    /// <param name="request">The booking of the completed stay and the rating value.</param>
    /// <returns>The stored rating.</returns>
    /// <response code="201">The rating was saved and associated with the house and the guest.</response>
    /// <response code="400">The payload is invalid (value outside 1..5, wrong house), or the booking belongs to another house.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The booking belongs to another user.</response>
    /// <response code="404">No house with the given id exists, or the booking does not exist.</response>
    /// <response code="409">The stay is not completed, or the booking has already been rated.</response>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(RatingSubmissionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RatingSubmissionResponse>> Create(int houseId, CreateHouseRatingRequest request)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        var (booking, error) = await ReviewEligibility.CheckCompletedStayAsync(
            _db, houseId, request.BookingId!.Value, userId!.Value, verb: "rated");
        if (error is not null)
        {
            return error;
        }

        if (await _db.HouseRatings.AnyAsync(rating => rating.BookingId == booking!.Id))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "This booking has already been rated."));
        }

        var rating = new HouseRating
        {
            HouseId = houseId,
            UserId = userId!.Value,
            BookingId = booking!.Id,
            Value = request.Value!.Value,
            CreatedAt = DateTime.UtcNow,
        };

        _db.HouseRatings.Add(rating);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two requests raced for the same booking; the unique index kept the promise.
            return Conflict(ErrorResponseExtensions.Plain(
                "This booking has already been rated."));
        }

        return StatusCode(StatusCodes.Status201Created, new RatingSubmissionResponse(
            rating.Id,
            rating.HouseId,
            rating.Value,
            rating.CreatedAt));
    }
}
