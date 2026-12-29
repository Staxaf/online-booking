using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// The completed-stay eligibility check shared by the review and the rating endpoints: a
/// guest may review or rate a house only through a booking of that house that they created,
/// that is confirmed and whose check-out day has arrived.
/// </summary>
internal static class ReviewEligibility
{
    /// <summary>
    /// Loads the booking behind a review or rating submission and checks the eligibility
    /// rules. Returns the booking together with a null error when the stay is completed;
    /// otherwise the booking is null and the error carries the matching HTTP result.
    /// </summary>
    /// <param name="db">Database context used for the lookup.</param>
    /// <param name="houseId">Id of the reviewed house (from the route).</param>
    /// <param name="bookingId">Id of the booking the submission belongs to.</param>
    /// <param name="userId">Id of the authenticated guest.</param>
    /// <param name="verb">What the guest tried to do ("reviewed" or "rated"), for messages.</param>
    public static async Task<(Booking? Booking, ActionResult? Error)> CheckCompletedStayAsync(
        AppDbContext db,
        int houseId,
        int bookingId,
        int userId,
        string verb)
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(booking => booking.Id == bookingId);
        if (booking is null)
        {
            return (null, new NotFoundObjectResult(ErrorResponseExtensions.Plain("Booking not found.")));
        }

        if (booking.HouseId != houseId)
        {
            return (null, new BadRequestObjectResult(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["bookingId"] = ["The booking is not for this house."],
            })));
        }

        if (booking.UserId != userId)
        {
            return (null, new ObjectResult(ErrorResponseExtensions.Plain(
                $"Only the guest of this booking can {verb} the house."))
            {
                StatusCode = StatusCodes.Status403Forbidden,
            });
        }

        if (booking.Status != BookingStatus.Confirmed)
        {
            return (null, new ConflictObjectResult(ErrorResponseExtensions.Plain(
                $"Only completed stays can be {verb}; this booking is {booking.Status.ToLowerInvariant()}.")));
        }

        // The stay ends on the check-out day, so the house can be reviewed from that day on.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (booking.CheckOut > today)
        {
            return (null, new ConflictObjectResult(ErrorResponseExtensions.Plain(
                $"The stay is not finished yet; the house can be {verb} from the check-out day.")));
        }

        return (booking, null);
    }
}
