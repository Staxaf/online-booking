using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Endpoints for submitting and reading written reviews of houses.
/// </summary>
[ApiController]
[Route("api/houses/{houseId:int}/reviews")]
[Produces("application/json")]
public class ReviewsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ReviewsController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Submits a written review of a house on behalf of the authenticated guest. The review
    /// belongs to a completed stay: the referenced booking must be a confirmed booking of
    /// this house created by the same guest whose check-out day has arrived. Each booking
    /// can carry at most one review.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/houses/1/reviews
    ///     {
    ///       "bookingId": 7,
    ///       "comment": "A wonderful stay — the cabin was spotless and the lake view is real."
    ///     }
    /// </remarks>
    /// <param name="houseId">Id of the reviewed house.</param>
    /// <param name="request">The booking of the completed stay and the review text.</param>
    /// <returns>The stored review with the author information.</returns>
    /// <response code="201">The review was saved and associated with the house and the guest.</response>
    /// <response code="400">The payload is invalid, or the booking belongs to another house.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The booking belongs to another user.</response>
    /// <response code="404">No house with the given id exists, or the booking does not exist.</response>
    /// <response code="409">The stay is not completed, or the booking has already been reviewed.</response>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ReviewResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReviewResponse>> Create(int houseId, CreateHouseReviewRequest request)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        var (booking, error) = await ReviewEligibility.CheckCompletedStayAsync(
            _db, houseId, request.BookingId!.Value, userId!.Value, verb: "reviewed");
        if (error is not null)
        {
            return error;
        }

        if (await _db.HouseReviews.AnyAsync(review => review.BookingId == booking!.Id))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "This booking has already been reviewed."));
        }

        var review = new HouseReview
        {
            HouseId = houseId,
            UserId = userId!.Value,
            BookingId = booking!.Id,
            Comment = request.Comment!.Trim(),
            CreatedAt = DateTime.UtcNow,
        };

        _db.HouseReviews.Add(review);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two requests raced for the same booking; the unique index kept the promise.
            return Conflict(ErrorResponseExtensions.Plain(
                "This booking has already been reviewed."));
        }

        var author = await _db.Users.AsNoTracking().FirstAsync(user => user.Id == review.UserId);
        return StatusCode(StatusCodes.Status201Created, new ReviewResponse(
            review.Id,
            review.HouseId,
            new ReviewAuthorResponse(author.Id, author.Name),
            review.Comment,
            review.CreatedAt));
    }

    /// <summary>
    /// Returns the reviews of a house, newest first, with the text, the author and the
    /// submission moment of every review. Public: no authentication required. Supports
    /// pagination; a house without reviews returns an empty list.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="query">Optional pagination parameters.</param>
    /// <returns>A page of the house reviews with pagination information.</returns>
    /// <response code="200">The reviews of the house; empty when there are none.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<ReviewResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<ReviewResponse>>> GetReviews(
        int houseId,
        [FromQuery] PaginationQuery query)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var (page, pageSize) = query.Normalize();

        var reviews = _db.HouseReviews
            .Where(review => review.HouseId == houseId)
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.Id);

        var totalItems = await reviews.CountAsync();

        var pageReviews = await reviews
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(review => new ReviewResponse(
                review.Id,
                review.HouseId,
                new ReviewAuthorResponse(review.User.Id, review.User.Name),
                review.Comment,
                review.CreatedAt))
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return Ok(new PagedResponse<ReviewResponse>(pageReviews, page, pageSize, totalItems, totalPages));
    }
}
