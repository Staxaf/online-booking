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
/// Endpoints for creating and managing houses offered for booking.
/// </summary>
[ApiController]
[Route("api/houses")]
[Produces("application/json")]
public class HousesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHouseDeletionGuard _deletionGuard;
    private readonly IAvailabilityValidator _availabilityValidator;

    public HousesController(AppDbContext db, IHouseDeletionGuard deletionGuard, IAvailabilityValidator availabilityValidator)
    {
        _db = db;
        _deletionGuard = deletionGuard;
        _availabilityValidator = availabilityValidator;
    }

    /// <summary>
    /// Creates a new house. Only house owners can create houses; the created house is
    /// automatically associated with the authenticated owner.
    /// </summary>
    /// <remarks>
    /// Sample request:
    ///
    ///     POST /api/houses
    ///     {
    ///       "name": "Sunny Lakeside Cabin",
    ///       "description": "A cozy wooden cabin right at the lake shore.",
    ///       "location": "Lake View Road 12, Carpathians",
    ///       "capacity": 4,
    ///       "basePrice": 95.50
    ///     }
    /// </remarks>
    /// <param name="request">House data.</param>
    /// <returns>The created house.</returns>
    /// <response code="201">The house was created and associated with the authenticated owner.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not a house owner.</response>
    [HttpPost]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(HouseResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<HouseResponse>> Create(CreateHouseRequest request)
    {
        var ownerId = User.GetUserId();

        var house = new House
        {
            OwnerId = ownerId!.Value,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Location = request.Location.Trim(),
            Capacity = request.Capacity,
            BasePrice = request.BasePrice,
            Currency = NormalizeCurrency(request.Currency) ?? "USD",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Houses.Add(house);
        await _db.SaveChangesAsync();

        // A freshly created house has no images yet, hence no cover URL.
        return StatusCode(StatusCodes.Status201Created, ToResponse(house, primaryImageUrl: null));
    }

    /// <summary>
    /// Updates the details of a house (name, description, location, capacity or base price).
    /// Only the owner of the house may change it; provided fields are updated and omitted
    /// fields keep their current values.
    /// </summary>
    /// <param name="id">Id of the house to update.</param>
    /// <param name="request">Fields to update.</param>
    /// <returns>The updated house.</returns>
    /// <response code="200">The house was updated.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(HouseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HouseResponse>> Update(int id, UpdateHouseRequest request)
    {
        var house = await _db.Houses.FindAsync(id);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can update it."));
        }

        if (request.Name is not null)
        {
            house.Name = request.Name.Trim();
        }

        if (request.Description is not null)
        {
            house.Description = request.Description.Trim();
        }

        if (request.Location is not null)
        {
            house.Location = request.Location.Trim();
        }

        if (request.Capacity is not null)
        {
            house.Capacity = request.Capacity.Value;
        }

        if (request.BasePrice is not null)
        {
            house.BasePrice = request.BasePrice.Value;
        }

        var currency = NormalizeCurrency(request.Currency);
        if (currency is not null)
        {
            house.Currency = currency;
        }

        house.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(ToResponse(house, await GetPrimaryImageUrlAsync(house.Id)));
    }

    /// <summary>
    /// Deletes a house. Only the owner of the house may delete it, and the deletion is
    /// prevented while the house has active bookings. Related records of the house
    /// (special prices, images) are removed with it.
    /// </summary>
    /// <param name="id">Id of the house to delete.</param>
    /// <returns>No content on success.</returns>
    /// <response code="204">The house was deleted.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house with the given id exists.</response>
    /// <response code="409">The house has active bookings and cannot be deleted.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        var house = await _db.Houses.FindAsync(id);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can delete it."));
        }

        if (await _deletionGuard.HasActiveBookingsAsync(house.Id))
        {
            return Conflict(ErrorResponseExtensions.Plain(
                "The house has active bookings and cannot be deleted."));
        }

        _db.Houses.Remove(house);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// Returns the list of all houses, newest first, with the main information (name,
    /// description, capacity and base price). Public: no authentication required.
    /// Supports pagination through the page and pageSize query parameters.
    /// </summary>
    /// <param name="query">Optional pagination parameters.</param>
    /// <returns>A page of houses with pagination information.</returns>
    /// <response code="200">The house list; empty when no houses exist.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<HouseResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<HouseResponse>>> GetAll([FromQuery] PaginationQuery query)
    {
        var (page, pageSize) = query.Normalize();

        var totalItems = await _db.Houses.CountAsync();
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var houses = await _db.Houses
            .OrderByDescending(house => house.CreatedAt)
            .ThenByDescending(house => house.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // One extra query covers every house of the page instead of a query per house.
        var primaryUrls = await GetPrimaryImageUrlsAsync(houses.Select(house => house.Id).ToList());

        var items = houses.Select(house => ToResponse(house, primaryUrls.GetValueOrDefault(house.Id))).ToList();
        return Ok(new PagedResponse<HouseResponse>(items, page, pageSize, totalItems, totalPages));
    }

    /// <summary>
    /// Searches houses by a free-text term. Houses whose name or description contains the
    /// term (case-insensitive) are returned as house cards with the main information; the
    /// guests filter narrows the results to houses whose capacity accommodates the requested
    /// number of guests, the check-in/check-out filter keeps only houses that are free for
    /// the whole period, and the price range filter compares the nightly base price
    /// (inclusive on both ends). Results can be sorted by price (asc/desc) and are paginated
    /// with a deterministic order. Public: no authentication required.
    /// </summary>
    /// <param name="query">The search term, the guests and date filters, optional pagination.</param>
    /// <returns>A page of matching houses with pagination information.</returns>
    /// <response code="200">The matching houses; empty when nothing matches.</response>
    /// <response code="400">A filter value is invalid.</response>
    [HttpGet("search")]
    [ProducesResponseType(typeof(PagedResponse<HouseResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<HouseResponse>>> Search([FromQuery] HouseSearchQuery query)
    {
        // The guests filter is a positive whole number of people.
        if (query.Guests is <= 0)
        {
            return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["guests"] = ["The number of guests must be a positive whole number."],
            }));
        }

        // The availability filter takes both ends of the period, and the period follows the
        // same rules as booking creation: check-out after check-in, no past dates.
        if (query.CheckIn is not null || query.CheckOut is not null)
        {
            if (query.CheckIn is null || query.CheckOut is null)
            {
                return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
                {
                    ["checkIn"] = ["Both checkIn and checkOut are required to filter by dates."],
                }));
            }

            if (query.CheckIn >= query.CheckOut)
            {
                return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
                {
                    ["checkOut"] = ["Check-out must be after check-in; a stay covers at least one night."],
                }));
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (query.CheckIn < today)
            {
                return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
                {
                    ["checkIn"] = ["Check-in must not be in the past; only future dates can be searched."],
                }));
            }
        }

        // The price range compares the nightly base price; both ends are inclusive and
        // the boundaries must not cross.
        if (query.MinPrice is < 0 || query.MaxPrice is < 0)
        {
            return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["minPrice"] = ["Prices must not be negative."],
            }));
        }

        if (query.MinPrice is decimal min && query.MaxPrice is decimal max && min > max)
        {
            return BadRequest(ErrorResponseExtensions.Validation(new Dictionary<string, string[]>
            {
                ["minPrice"] = ["The minimum price must not be greater than the maximum price."],
            }));
        }

        // Sorting by price: the field must be "price" and the direction asc or desc; a
        // direction without a sort field is meaningless and rejected. Sorting is applied
        // before pagination, with the identifier as the stable tiebreaker for equal prices.
        string? priceSortDirection = null;
        if (!string.IsNullOrWhiteSpace(query.SortBy) || !string.IsNullOrWhiteSpace(query.SortDir))
        {
            var sortBy = query.SortBy?.Trim();
            var sortDir = string.IsNullOrWhiteSpace(query.SortDir) ? "asc" : query.SortDir.Trim().ToLowerInvariant();

            if (!string.Equals(sortBy, "price", StringComparison.OrdinalIgnoreCase)
                || (sortDir != "asc" && sortDir != "desc"))
            {
                return BadRequest(ErrorResponseExtensions.Plain(
                    "sortBy must be price, and sortDir must be asc or desc."));
            }

            priceSortDirection = sortDir;
        }

        var (page, pageSize) = query.Normalize();

        var houses = _db.Houses.AsQueryable();

        // The free-text term is matched against the name and the description of every
        // house, case-insensitively; houses without a match are not returned.
        var term = query.Q?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var pattern = term.ToLowerInvariant();
            houses = houses.Where(house =>
                house.Name.ToLower().Contains(pattern) ||
                house.Description.ToLower().Contains(pattern));
        }

        // Only houses that can accommodate the requested number of guests.
        if (query.Guests is int guests)
        {
            houses = houses.Where(house => house.Capacity >= guests);
        }

        // Only houses whose nightly base price lies inside the requested range.
        if (query.MinPrice is decimal lowerBound)
        {
            houses = houses.Where(house => house.BasePrice >= lowerBound);
        }

        if (query.MaxPrice is decimal upperBound)
        {
            houses = houses.Where(house => house.BasePrice <= upperBound);
        }

        // The availability filter reuses the shared booking period validation, so the
        // results can never offer a house that booking creation would reject. Houses with
        // pending or confirmed bookings covering a night of the period are excluded;
        // cancelled bookings leave their dates free.
        if (query.CheckIn is DateOnly filterCheckIn && query.CheckOut is DateOnly filterCheckOut)
        {
            var candidates = await houses.ToListAsync();
            var available = new List<House>(candidates.Count);
            foreach (var candidate in candidates)
            {
                var availability = await _availabilityValidator.ValidateAsync(
                    candidate.Id, filterCheckIn, filterCheckOut);
                if (availability.IsAvailable)
                {
                    available.Add(candidate);
                }
            }

            var ordered = (priceSortDirection switch
            {
                "asc" => available.OrderBy(house => house.BasePrice).ThenBy(house => house.Id),
                "desc" => available.OrderByDescending(house => house.BasePrice).ThenByDescending(house => house.Id),
                _ => available.OrderByDescending(house => house.CreatedAt).ThenByDescending(house => house.Id),
            }).ToList();

            return Ok(await ToPagedResponseAsync(
                ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                page,
                pageSize,
                ordered.Count));
        }

        // Deterministic order so pages stay consistent: by price when requested, otherwise
        // newest first, always with the identifier as the tiebreaker. SQLite cannot order by
        // decimal values, so the price is ordered through a double cast (safe for the
        // two-decimal currency amounts the API accepts).
        houses = priceSortDirection switch
        {
            "asc" => houses.OrderBy(house => (double)house.BasePrice).ThenBy(house => house.Id),
            "desc" => houses.OrderByDescending(house => (double)house.BasePrice).ThenByDescending(house => house.Id),
            _ => houses.OrderByDescending(house => house.CreatedAt).ThenByDescending(house => house.Id),
        };

        var totalItems = await houses.CountAsync();

        var matches = await houses
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(await ToPagedResponseAsync(matches, page, pageSize, totalItems));
    }

    /// <summary>
    /// Builds the paged response for a page of houses: pagination metadata plus the house
    /// cards, with the primary images fetched in one query.
    /// </summary>
    private async Task<PagedResponse<HouseResponse>> ToPagedResponseAsync(
        IReadOnlyList<House> houses,
        int page,
        int pageSize,
        int totalItems)
    {
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        var primaryUrls = await GetPrimaryImageUrlsAsync(houses.Select(house => house.Id).ToList());

        var items = houses
            .Select(house => ToResponse(house, primaryUrls.GetValueOrDefault(house.Id)))
            .ToList();
        return new PagedResponse<HouseResponse>(items, page, pageSize, totalItems, totalPages);
    }

    /// <summary>
    /// Returns the details of a house by its id, including public information about the owner.
    /// Requests for non-existing houses return 404.
    /// </summary>
    /// <param name="id">Id of the house.</param>
    /// <returns>The house details.</returns>
    /// <response code="200">The house details with public owner information.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(HouseDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HouseDetailResponse>> GetById(int id)
    {
        var house = await _db.Houses
            .Include(houseEntity => houseEntity.Owner)
            .FirstOrDefaultAsync(houseEntity => houseEntity.Id == id);

        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        return Ok(new HouseDetailResponse(
            house.Id,
            house.Name,
            house.Description,
            house.Location,
            house.Capacity,
            house.BasePrice,
            house.Currency,
            await GetPrimaryImageUrlAsync(house.Id),
            new OwnerPublicInfo(house.Owner.Id, house.Owner.Name),
            house.CreatedAt,
            house.UpdatedAt));
    }

    /// <summary>
    /// Returns all houses that belong to the authenticated owner. The owner identity comes
    /// from the authentication token, so only the owner's own properties are returned.
    /// </summary>
    /// <returns>The list of the owner's houses (empty when the owner has none).</returns>
    /// <response code="200">The owner's houses.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The authenticated account is not a house owner.</response>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(IReadOnlyList<HouseResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<HouseResponse>>> GetMine()
    {
        var ownerId = User.GetUserId();

        var houses = await _db.Houses
            .Where(house => house.OwnerId == ownerId)
            .OrderByDescending(house => house.CreatedAt)
            .ThenByDescending(house => house.Id)
            .ToListAsync();

        var primaryUrls = await GetPrimaryImageUrlsAsync(houses.Select(house => house.Id).ToList());

        return Ok(houses.Select(house => ToResponse(house, primaryUrls.GetValueOrDefault(house.Id))).ToList());
    }

    /// <summary>Upper-cases a currency code, or returns null for null/empty input.</summary>
    internal static string? NormalizeCurrency(string? currency) =>
        string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();

    internal static HouseResponse ToResponse(House house, string? primaryImageUrl) =>
        new(house.Id, house.Name, house.Description, house.Location, house.Capacity,
            house.BasePrice, house.Currency, primaryImageUrl, house.OwnerId, house.CreatedAt, house.UpdatedAt);

    /// <summary>
    /// Returns the URL of the primary (cover) image of a house, or null when the house has
    /// no primary image.
    /// </summary>
    private async Task<string?> GetPrimaryImageUrlAsync(int houseId) =>
        await _db.HouseImages
            .Where(image => image.HouseId == houseId && image.IsPrimary)
            .Select(image => image.Url)
            .FirstOrDefaultAsync();

    /// <summary>
    /// Returns the URLs of the primary images of many houses in a single query,
    /// keyed by house id; houses without a primary image are absent from the map.
    /// </summary>
    private async Task<IReadOnlyDictionary<int, string>> GetPrimaryImageUrlsAsync(IReadOnlyCollection<int> houseIds) =>
        await _db.HouseImages
            .Where(image => image.IsPrimary && houseIds.Contains(image.HouseId))
            .ToDictionaryAsync(image => image.HouseId, image => image.Url);
}
