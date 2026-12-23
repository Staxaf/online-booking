using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Availability information of a house: the calendar with the status of every date of a
/// period. Public information, so guests can see free and busy dates before booking.
/// </summary>
[ApiController]
[Route("api/houses/{houseId:int}")]
[Produces("application/json")]
public class AvailabilityController : ControllerBase
{
    /// <summary>Maximum number of dates returned per calendar request.</summary>
    public const int MaxCalendarDays = 366;

    private readonly AppDbContext _db;

    public AvailabilityController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Returns the availability calendar of a house: every date of the requested period
    /// (both ends included) with its status — <c>available</c>, <c>occupied</c> (pending
    /// booking) or <c>blocked</c> (confirmed booking). The statuses are derived from the
    /// pending and confirmed bookings of the house; dates of cancelled bookings are free.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="from">First date of the period (inclusive), format YYYY-MM-DD.</param>
    /// <param name="to">Last date of the period (inclusive), format YYYY-MM-DD.</param>
    /// <returns>One entry per date of the period with its availability status.</returns>
    /// <response code="200">The calendar of the requested period.</response>
    /// <response code="400">The period is missing, invalid or too long.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet("availability-calendar")]
    [ProducesResponseType(typeof(AvailabilityCalendarResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AvailabilityCalendarResponse>> GetCalendar(
        int houseId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        if (from is null || to is null)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "The from and to query parameters (YYYY-MM-DD) are required."));
        }

        if (from.Value > to.Value)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "The from date must not be after the to date."));
        }

        if (to.Value.DayNumber - from.Value.DayNumber + 1 > MaxCalendarDays)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                $"The requested period is too long; at most {MaxCalendarDays} dates can be returned at once."));
        }

        // Active bookings whose nights intersect the requested period. A booking covers the
        // nights from check-in (inclusive) to check-out (exclusive).
        var bookings = await _db.Bookings
            .Where(booking => booking.HouseId == houseId
                && booking.Status != BookingStatus.Cancelled
                && booking.CheckIn <= to.Value
                && from.Value < booking.CheckOut)
            .Select(booking => new BookingPeriodSnapshot(booking.Status, booking.CheckIn, booking.CheckOut))
            .ToListAsync();

        var dates = new List<CalendarDayResponse>(to.Value.DayNumber - from.Value.DayNumber + 1);
        for (var date = from.Value; date <= to.Value; date = date.AddDays(1))
        {
            var status = StatusOfDate(date, bookings);
            dates.Add(new CalendarDayResponse(date, status));
        }

        return Ok(new AvailabilityCalendarResponse(houseId, from.Value, to.Value, dates));
    }

    /// <summary>
    /// Returns the list of occupied dates of a house: the nights covered by its pending and
    /// confirmed bookings. Dates of cancelled bookings are excluded. The optional
    /// <paramref name="from"/>/<paramref name="to"/> query parameters limit the response to
    /// a period; without them all occupied dates are returned.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="from">Optional first date of the filter period (inclusive), YYYY-MM-DD.</param>
    /// <param name="to">Optional last date of the filter period (inclusive), YYYY-MM-DD.</param>
    /// <returns>The occupied dates, ascending; an empty list when the house has no active bookings.</returns>
    /// <response code="200">The occupied dates of the house.</response>
    /// <response code="400">The filter period is invalid (only one bound given, or from after to).</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet("occupied-dates")]
    [ProducesResponseType(typeof(HouseDatesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HouseDatesResponse>> GetOccupiedDates(
        int houseId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        if (from is null != (to is null))
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "Provide both the from and to query parameters (YYYY-MM-DD), or neither."));
        }

        if (from > to)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "The from date must not be after the to date."));
        }

        var bookings = await _db.Bookings
            .Where(booking => booking.HouseId == houseId && booking.Status != BookingStatus.Cancelled)
            .Select(booking => new { booking.CheckIn, booking.CheckOut })
            .ToListAsync();

        var occupiedDates = bookings
            .SelectMany(booking => BookingPeriod.Nights(booking.CheckIn, booking.CheckOut))
            .Where(night => from is null || (night >= from.Value && night <= to.Value))
            .Distinct()
            .OrderBy(night => night)
            .ToList();

        return Ok(new HouseDatesResponse(houseId, occupiedDates));
    }

    /// <summary>
    /// Returns the list of available dates of a house: the dates that can still be booked.
    /// Availability is computed as the dates of the period not covered by pending or
    /// confirmed bookings, and past dates are always excluded — only future dates can be
    /// booked. The optional <paramref name="from"/>/<paramref name="to"/> query parameters
    /// limit the period; without them the next year from today is returned.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="from">Optional first date of the period (inclusive), YYYY-MM-DD.</param>
    /// <param name="to">Optional last date of the period (inclusive), YYYY-MM-DD.</param>
    /// <returns>The available dates, ascending; an empty list when no dates are available in the period.</returns>
    /// <response code="200">The available dates of the house.</response>
    /// <response code="400">The filter period is invalid (only one bound given, from after to, or an unparseable date).</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet("available-dates")]
    [ProducesResponseType(typeof(HouseDatesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HouseDatesResponse>> GetAvailableDates(
        int houseId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        if (from is null != (to is null))
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "Provide both the from and to query parameters (YYYY-MM-DD), or neither."));
        }

        if (from > to)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "The from date must not be after the to date."));
        }

        // Only future dates can be booked: the period starts at the earliest from today,
        // and defaults to the next year when no filter is given.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var periodStart = from is null || from.Value <= today ? today : from.Value;
        var periodEnd = to is null ? today.AddDays(MaxCalendarDays - 1) : to.Value;

        if (periodEnd < periodStart)
        {
            // The requested period lies entirely in the past.
            return Ok(new HouseDatesResponse(houseId, []));
        }

        var bookings = await _db.Bookings
            .Where(booking => booking.HouseId == houseId && booking.Status != BookingStatus.Cancelled)
            .Select(booking => new { booking.CheckIn, booking.CheckOut })
            .ToListAsync();

        var occupiedNights = bookings
            .SelectMany(booking => BookingPeriod.Nights(booking.CheckIn, booking.CheckOut))
            .Where(night => night >= periodStart && night <= periodEnd)
            .ToHashSet();

        var availableDates = new List<DateOnly>();
        for (var date = periodStart; date <= periodEnd; date = date.AddDays(1))
        {
            if (!occupiedNights.Contains(date))
            {
                availableDates.Add(date);
            }
        }

        return Ok(new HouseDatesResponse(houseId, availableDates));
    }

    /// <summary>
    /// The status of one date: blocked when a confirmed booking covers it, occupied when a
    /// pending booking covers it, available otherwise.
    /// </summary>
    private static string StatusOfDate(DateOnly date, IReadOnlyList<BookingPeriodSnapshot> bookings)
    {
        var coveredByConfirmed = false;
        var coveredByPending = false;

        foreach (var booking in bookings)
        {
            if (booking.CheckIn <= date && date < booking.CheckOut)
            {
                if (booking.Status == BookingStatus.Confirmed)
                {
                    coveredByConfirmed = true;
                }
                else
                {
                    coveredByPending = true;
                }
            }
        }

        if (coveredByConfirmed)
        {
            return "blocked";
        }

        return coveredByPending ? "occupied" : "available";
    }

    /// <summary>The booking fields used by the calendar derivation.</summary>
    private sealed record BookingPeriodSnapshot(string Status, DateOnly CheckIn, DateOnly CheckOut);
}
