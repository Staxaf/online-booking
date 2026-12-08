using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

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

    public HousesController(AppDbContext db)
    {
        _db = db;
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
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Houses.Add(house);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToResponse(house));
    }

    internal static HouseResponse ToResponse(House house) =>
        new(house.Id, house.Name, house.Description, house.Location, house.Capacity,
            house.BasePrice, house.OwnerId, house.CreatedAt, house.UpdatedAt);
}
