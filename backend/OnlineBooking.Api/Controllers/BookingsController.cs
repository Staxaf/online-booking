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
/// Endpoints for creating and managing bookings of houses.
/// </summary>
[ApiController]
[Route("api/bookings")]
[Produces("application/json")]
public class BookingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAvailabilityValidator _availabilityValidator;
    private readonly ICostCalculator _costCalculator;
    private readonly IBookingStatusService _bookingStatusService;
    private readonly IBookingCancellationService _bookingCancellationService;
    private readonly IPromoCodeValidator _promoCodeValidator;
    private readonly IPromoDiscountCalculator _promoDiscountCalculator;

    public BookingsController(
        AppDbContext db,
        IAvailabilityValidator availabilityValidator,
        ICostCalculator costCalculator,
        IBookingStatusService bookingStatusService,
        IBookingCancellationService bookingCancellationService,
        IPromoCodeValidator promoCodeValidator,
        IPromoDiscountCalculator promoDiscountCalculator)
    {
        _db = db;
        _availabilityValidator = availabilityValidator;
        _costCalculator = costCalculator;
        _bookingStatusService = bookingStatusService;
        _bookingCancellationService = bookingCancellationService;
        _promoCodeValidator = promoCodeValidator;
        _promoDiscountCalculator = promoDiscountCalculator;
    }

    /// <summary>
    /// Creates a booking for the authenticated user. The number of guests is optional and
    /// defaults to a single guest; it is validated against the capacity of the house, the
    /// period is re-validated against the existing bookings of the house inside the same
    /// transaction that saves the booking, so two users can never book the same dates; the
    /// total cost is calculated at the moment of creation, an optional promo code discounts
    /// it through the shared validation and calculation, and the booking starts with the
    /// pending status.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/bookings
    ///     {
    ///       "houseId": 1,
    ///       "checkIn": "2027-06-10",
    ///       "checkOut": "2027-06-14",
    ///       "promoCode": "SUMMER10"
    ///     }
    /// </remarks>
    /// <param name="request">Booking data; the number of guests defaults to 1 when omitted.</param>
    /// <returns>The created booking with the calculated total cost.</returns>
    /// <response code="201">The booking was created with the pending status.</response>
    /// <response code="400">The payload is invalid (dates, guests), the stay starts in the past, or the promo code is invalid, expired or exhausted.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="404">No house with the given id exists.</response>
    /// <response code="409">The selected period is not available; the conflicting dates are returned.</response>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(BookingResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(BookingConflictResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingResponse>> Create(CreateBookingRequest request)
    {
        var userId = User.GetUserId();

        if (request.CheckIn >= request.CheckOut)
        {
            return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["checkOut"] = ["Check-out must be after check-in; a stay covers at least one night."],
            }));
        }

        // Only future dates can be booked.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.CheckIn < today)
        {
            return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["checkIn"] = ["Check-in must not be in the past; only future dates can be booked."],
            }));
        }

        var house = await _db.Houses.FindAsync(request.HouseId!.Value);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        // The number of guests may not exceed the capacity of the house; the limit comes from
        // the current house data at the moment of booking. An omitted count defaults to one
        // guest, which every house accommodates.
        if (request.Guests is int guests && guests > house.Capacity)
        {
            return BadRequest(new GuestCapacityErrorResponse(
                "Validation failed",
                new Dictionary<string, string[]>
                {
                    ["guests"] = [$"This house accommodates at most {house.Capacity} guests."],
                },
                house.Capacity));
        }

        // The availability of a period can change between the moment the client checks the
        // dates and the moment the booking is submitted. Validation therefore runs again
        // here, inside the same transaction that saves the booking, applying the same
        // overlap rules as the shared booking period validation. When the period is taken,
        // the conflicting nights of the requested stay are returned.
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var availability = await _availabilityValidator.ValidateAsync(house.Id, request.CheckIn!.Value, request.CheckOut!.Value);
        if (!availability.IsAvailable)
        {
            return Conflict(new BookingConflictResponse(
                "The selected period is not available for this house.",
                availability.ConflictingDates));
        }

        // The total cost is calculated at the moment of creation and stored with the booking.
        var specialPrices = await _db.SpecialPrices
            .Where(specialPrice => specialPrice.HouseId == house.Id)
            .ToListAsync();
        var cost = _costCalculator.Calculate(house, specialPrices, request.CheckIn!.Value, request.CheckOut!.Value);

        // The optional promo code is validated with the shared rules inside the same
        // transaction: an invalid, expired or exhausted code rejects the request with its
        // reason; a valid code discounts the calculated total through the shared discount
        // calculation. Bookings without a code keep the undiscounted behavior.
        Models.PromoCode? appliedPromoCode = null;
        var promoCode = string.IsNullOrWhiteSpace(request.PromoCode) ? null : request.PromoCode.Trim();
        if (promoCode is not null)
        {
            var validation = await _promoCodeValidator.ValidateAsync(promoCode, userId);
            if (!validation.IsValid)
            {
                return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
                {
                    ["promoCode"] = [validation.Message],
                }));
            }

            appliedPromoCode = validation.PromoCode!;
        }

        var discount = appliedPromoCode is null
            ? new PromoDiscount(cost.BaseTotal, 0m, cost.BaseTotal)
            : _promoDiscountCalculator.Apply(cost.BaseTotal, appliedPromoCode);

        var booking = new Booking
        {
            HouseId = house.Id,
            UserId = userId!.Value,
            CheckIn = request.CheckIn!.Value,
            CheckOut = request.CheckOut!.Value,
            Guests = request.Guests ?? 1,
            Status = BookingStatus.Pending,
            BaseTotalPrice = discount.BaseTotal,
            DiscountAmount = discount.DiscountAmount,
            TotalPrice = discount.FinalTotal,
            PromoCode = appliedPromoCode?.Code ?? promoCode,
            PromoCodeId = appliedPromoCode?.Id,
            Currency = cost.Currency,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Bookings.Add(booking);

        // Applying the code reserves one usage of it: the record links the code, the
        // booking and the user, and is saved in the same transaction, so a code can never
        // be overused even under concurrent requests.
        if (appliedPromoCode is not null)
        {
            _db.PromoCodeUsages.Add(new PromoCodeUsage
            {
                PromoCodeId = appliedPromoCode.Id,
                Booking = booking,
                UserId = booking.UserId,
                ReservedAt = booking.CreatedAt,
            });
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return StatusCode(StatusCodes.Status201Created, await ToResponseAsync(booking));
    }

    /// <summary>
    /// Returns all bookings created by the authenticated user, newest first by default.
    /// Supports sorting by creation date or check-in date and pagination; each booking
    /// includes the house information, the stay period, the number of guests, the total
    /// price and the status.
    /// </summary>
    /// <param name="query">Optional sorting and pagination parameters.</param>
    /// <returns>A page of the user's bookings with pagination information.</returns>
    /// <response code="200">The authenticated user's bookings; empty when they have none.</response>
    /// <response code="400">The sorting parameters are invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(PagedResponse<BookingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResponse<BookingResponse>>> GetMine([FromQuery] BookingsQuery query)
    {
        var sorting = query.NormalizeSorting();
        if (sorting is null)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "sortBy must be createdAt or checkIn, and sortDir must be asc or desc."));
        }

        var userId = User.GetUserId();
        var (page, pageSize) = query.Normalize();

        IQueryable<Booking> bookingsQuery = _db.Bookings
            .Include(booking => booking.House)
            .Include(booking => booking.User)
            .Where(booking => booking.UserId == userId);

        bookingsQuery = (sorting.Value.SortBy, sorting.Value.SortDir) switch
        {
            ("createdat", "asc") => bookingsQuery.OrderBy(booking => booking.CreatedAt).ThenBy(booking => booking.Id),
            ("createdat", "desc") => bookingsQuery.OrderByDescending(booking => booking.CreatedAt).ThenByDescending(booking => booking.Id),
            ("checkin", "asc") => bookingsQuery.OrderBy(booking => booking.CheckIn).ThenBy(booking => booking.Id),
            ("checkin", "desc") => bookingsQuery.OrderByDescending(booking => booking.CheckIn).ThenByDescending(booking => booking.Id),
            _ => bookingsQuery,
        };

        var totalItems = await bookingsQuery.CountAsync();
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var bookings = await bookingsQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = await ToResponsesAsync(bookings);
        return Ok(new PagedResponse<BookingResponse>(items, page, pageSize, totalItems, totalPages));
    }

    /// <summary>
    /// Returns all bookings for the houses of the authenticated owner, newest first by
    /// default. Supports filtering by booking status and by house, sorting by creation date
    /// or check-in date, and pagination; each booking includes the guest information, the
    /// stay period, the number of guests, the total price and the status.
    /// </summary>
    /// <param name="query">Optional status and house filters, sorting and pagination.</param>
    /// <returns>A page of the bookings of the owner's houses with pagination information.</returns>
    /// <response code="200">The bookings of the owner's houses; empty when there are none.</response>
    /// <response code="400">The filter or sorting parameters are invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not a house owner.</response>
    [HttpGet("owner")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(PagedResponse<BookingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<BookingResponse>>> GetForOwner([FromQuery] OwnerBookingsQuery query)
    {
        var sorting = query.NormalizeSorting();
        if (sorting is null)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "sortBy must be createdAt or checkIn, and sortDir must be asc or desc."));
        }

        var status = query.NormalizeStatus();
        if (status == "")
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                "status must be Pending, Confirmed or Cancelled."));
        }

        var ownerId = User.GetUserId();
        var (page, pageSize) = query.Normalize();

        // Only bookings for the owner's own houses; the house filter never leaks other
        // owners' bookings because it is applied on top of the ownership restriction.
        IQueryable<Booking> bookingsQuery = _db.Bookings
            .Include(booking => booking.House)
            .Include(booking => booking.User)
            .Where(booking => booking.House.OwnerId == ownerId);

        if (status is not null)
        {
            bookingsQuery = bookingsQuery.Where(booking => booking.Status == status);
        }

        if (query.HouseId is not null)
        {
            bookingsQuery = bookingsQuery.Where(booking => booking.HouseId == query.HouseId);
        }

        bookingsQuery = (sorting.Value.SortBy, sorting.Value.SortDir) switch
        {
            ("createdat", "asc") => bookingsQuery.OrderBy(booking => booking.CreatedAt).ThenBy(booking => booking.Id),
            ("createdat", "desc") => bookingsQuery.OrderByDescending(booking => booking.CreatedAt).ThenByDescending(booking => booking.Id),
            ("checkin", "asc") => bookingsQuery.OrderBy(booking => booking.CheckIn).ThenBy(booking => booking.Id),
            ("checkin", "desc") => bookingsQuery.OrderByDescending(booking => booking.CheckIn).ThenByDescending(booking => booking.Id),
            _ => bookingsQuery,
        };

        var totalItems = await bookingsQuery.CountAsync();
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var bookings = await bookingsQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = await ToResponsesAsync(bookings);
        return Ok(new PagedResponse<BookingResponse>(items, page, pageSize, totalItems, totalPages));
    }

    /// <summary>
    /// Confirms a pending booking. Only the owner of the booked house may confirm; the
    /// period is re-checked before the confirmation, so the operation is rejected when the
    /// dates are already taken by another confirmed booking. On success the covered dates
    /// are blocked automatically.
    /// </summary>
    /// <param name="id">Id of the booking to confirm.</param>
    /// <returns>The updated booking with the confirmed status.</returns>
    /// <response code="200">The booking was confirmed; its dates are blocked.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated user is not the owner of the booked house.</response>
    /// <response code="404">No booking with the given id exists.</response>
    /// <response code="409">The booking is not pending, or its dates are taken by another confirmed booking.</response>
    [HttpPost("{id:int}/confirm")]
    [Authorize]
    [ProducesResponseType(typeof(BookingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingResponse>> Confirm(int id)
    {
        var booking = await _db.Bookings
            .Include(booking => booking.House)
            .Include(booking => booking.User)
            .FirstOrDefaultAsync(booking => booking.Id == id);

        if (booking is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Booking not found."));
        }

        var userId = User.GetUserId();
        if (booking.House.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can confirm a booking."));
        }

        if (booking.Status != BookingStatus.Pending)
        {
            return Conflict(ErrorResponseExtensions.Plain(
                $"Only pending bookings can be confirmed; this booking is {booking.Status.ToLowerInvariant()}."));
        }

        // Re-check the period: another confirmed booking may have taken the dates while
        // this request was pending.
        var confirmation = await _availabilityValidator.ValidateForConfirmationAsync(
            booking.Id, booking.HouseId, booking.CheckIn, booking.CheckOut);
        if (!confirmation.IsAvailable)
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "The dates of this booking are already taken by another confirmed booking."));
        }

        // Between creation and confirmation the prices may have changed — the owner may have
        // updated the base price or the special-date rates. The confirmation therefore
        // recalculates the cost from the current prices and re-applies the stored promo code
        // discount on top of the new base total, so the stored amount always matches the
        // pricing rules. The update is saved together with the status change in one atomic
        // operation, and the final amount is visible to both the guest and the owner.
        var specialPrices = await _db.SpecialPrices
            .Where(specialPrice => specialPrice.HouseId == booking.HouseId)
            .ToListAsync();
        var cost = _costCalculator.Calculate(booking.House, specialPrices, booking.CheckIn, booking.CheckOut);

        PromoDiscount discount;
        if (booking.PromoCodeId is int promoCodeId)
        {
            // The linked promo code keeps its reserved usage for this booking, so the
            // discount is re-applied even if the code itself has since been deactivated.
            var promoCode = await _db.PromoCodes.FindAsync(promoCodeId);
            discount = promoCode is null
                ? new PromoDiscount(cost.BaseTotal, 0m, cost.BaseTotal)
                : _promoDiscountCalculator.Apply(cost.BaseTotal, promoCode);
        }
        else
        {
            discount = new PromoDiscount(cost.BaseTotal, 0m, cost.BaseTotal);
        }

        booking.BaseTotalPrice = discount.BaseTotal;
        booking.DiscountAmount = discount.DiscountAmount;
        booking.TotalPrice = discount.FinalTotal;

        var transition = await _bookingStatusService.TransitionAsync(booking, BookingStatus.Confirmed, userId!.Value);
        if (!transition.Success)
        {
            return transition.Failure == TransitionFailure.NotAllowedForActor
                ? StatusCode(StatusCodes.Status403Forbidden, ErrorResponseExtensions.Plain(transition.Message!))
                : Conflict(ErrorResponseExtensions.Plain(transition.Message!));
        }

        return Ok(await ToResponseAsync(booking));
    }

    /// <summary>
    /// Cancels a booking. The owner of the booked house and the guest who created the
    /// booking can cancel it; pending and confirmed bookings can be cancelled, and
    /// cancelling an already cancelled booking is rejected. On success the covered dates
    /// are released automatically and become bookable again.
    /// </summary>
    /// <param name="id">Id of the booking to cancel.</param>
    /// <returns>The updated booking with the cancelled status.</returns>
    /// <response code="200">The booking was cancelled; its dates are free again.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated user is neither the owner of the booked house nor the booking guest.</response>
    /// <response code="404">No booking with the given id exists.</response>
    /// <response code="409">The booking is already cancelled.</response>
    [HttpPost("{id:int}/cancel")]
    [Authorize]
    [ProducesResponseType(typeof(BookingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingResponse>> Cancel(int id)
    {
        var booking = await _db.Bookings
            .Include(booking => booking.House)
            .Include(booking => booking.User)
            .FirstOrDefaultAsync(booking => booking.Id == id);

        if (booking is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Booking not found."));
        }

        var userId = User.GetUserId();

        // The house owner and the booking guest may cancel; everyone else is rejected.
        if (booking.House.OwnerId != userId && booking.UserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house or the booking guest can cancel this booking."));
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            return Conflict(ErrorResponseExtensions.Plain("This booking is already cancelled."));
        }

        // The shared cancellation flow: the status change and the release of the covered
        // dates happen in one atomic operation.
        var cancellation = await _bookingCancellationService.CancelAsync(booking, userId!.Value);
        if (!cancellation.Success)
        {
            return cancellation.Failure == TransitionFailure.NotAllowedForActor
                ? StatusCode(StatusCodes.Status403Forbidden, ErrorResponseExtensions.Plain(cancellation.Message!))
                : Conflict(ErrorResponseExtensions.Plain(cancellation.Message!));
        }

        return Ok(await ToResponseAsync(booking));
    }

    /// <summary>
    /// Returns the details of a booking by its id. Access is limited to the participants of
    /// the booking: the user who created it and the owner of the booked house.
    /// </summary>
    /// <param name="id">Id of the booking.</param>
    /// <returns>The booking details with house and guest information.</returns>
    /// <response code="200">The booking details.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated user is not a participant of the booking.</response>
    /// <response code="404">No booking with the given id exists.</response>
    [HttpGet("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(BookingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingResponse>> GetById(int id)
    {
        var booking = await _db.Bookings
            .Include(booking => booking.House)
            .Include(booking => booking.User)
            .FirstOrDefaultAsync(booking => booking.Id == id);

        if (booking is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Booking not found."));
        }

        // Only the booking guest and the owner of the booked house may view the details.
        var userId = User.GetUserId();
        if (booking.UserId != userId && booking.House.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the booking guest and the house owner can view this booking."));
        }

        return Ok(await ToResponseAsync(booking));
    }

    /// <summary>Builds the public response for a booking, with house and guest information.</summary>
    internal async Task<BookingResponse> ToResponseAsync(Booking booking) =>
        (await ToResponsesAsync([booking]))[0];

    /// <summary>
    /// Builds the public responses for many bookings. House and guest information comes from
    /// the loaded navigations when present, and the primary images are fetched in one query.
    /// </summary>
    internal async Task<IReadOnlyList<BookingResponse>> ToResponsesAsync(IReadOnlyCollection<Booking> bookings)
    {
        var houseIds = bookings.Select(booking => booking.HouseId).Distinct().ToList();
        var primaryImageUrls = await _db.HouseImages
            .Where(image => image.IsPrimary && houseIds.Contains(image.HouseId))
            .ToDictionaryAsync(image => image.HouseId, image => image.Url);

        var responses = new List<BookingResponse>(bookings.Count);
        foreach (var booking in bookings)
        {
            var house = booking.House ?? await _db.Houses.AsNoTracking().FirstAsync(h => h.Id == booking.HouseId);
            var guest = booking.User ?? await _db.Users.AsNoTracking().FirstAsync(u => u.Id == booking.UserId);

            responses.Add(new BookingResponse(
                booking.Id,
                new BookingHouseInfo(
                    house.Id,
                    house.Name,
                    house.Location,
                    house.Capacity,
                    house.BasePrice,
                    house.Currency,
                    primaryImageUrls.GetValueOrDefault(house.Id)),
                new BookingGuestInfo(guest.Id, guest.Name),
                booking.CheckIn,
                booking.CheckOut,
                booking.Guests,
                booking.Status,
                booking.BaseTotalPrice,
                booking.DiscountAmount,
                booking.TotalPrice,
                booking.Currency,
                booking.PromoCode,
                booking.CreatedAt,
                booking.UpdatedAt,
                booking.CancelledAt,
                booking.CancelledBy));
        }

        return responses;
    }
}
