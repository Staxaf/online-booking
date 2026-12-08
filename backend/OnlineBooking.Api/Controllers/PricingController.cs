using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Pricing information of a house: effective daily prices for a period.
/// </summary>
[ApiController]
[Route("api/houses/{houseId:int}")]
[Produces("application/json")]
public class PricingController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPricingService _pricing;

    public PricingController(AppDbContext db, IPricingService pricing)
    {
        _db = db;
        _pricing = pricing;
    }

    /// <summary>
    /// Returns the effective price for every date of the requested range: the special price of
    /// the date when one exists, the base price otherwise. Public information.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="from">First date of the range (inclusive), format YYYY-MM-DD.</param>
    /// <param name="to">Last date of the range (inclusive), format YYYY-MM-DD.</param>
    /// <returns>One entry per date of the range with the effective price, plus the currency.</returns>
    /// <response code="200">The effective price for every date of the range.</response>
    /// <response code="400">The range is missing or invalid.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet("daily-prices")]
    [ProducesResponseType(typeof(DailyPricesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DailyPricesResponse>> GetDailyPrices(int houseId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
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

        IReadOnlyList<SpecialPrice> specialPrices = await _db.SpecialPrices
            .Where(specialPrice => specialPrice.HouseId == houseId)
            .ToListAsync();

        IReadOnlyList<DailyPrice> days;
        try
        {
            days = _pricing.GetDailyPrices(house, specialPrices, from.Value, to.Value);
        }
        catch (ArgumentException error)
        {
            return BadRequest(ErrorResponseExtensions.Plain(error.Message));
        }

        return Ok(new DailyPricesResponse(
            house.Currency,
            days.Select(day => new DailyPriceResponse(day.Date, day.Price, day.IsSpecial)).ToList()));
    }
}
