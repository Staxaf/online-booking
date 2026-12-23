using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the shared booking period availability validation against the real database:
/// pending and confirmed bookings make their nights unavailable, cancelled bookings do not,
/// and the conflicting dates are reported.
/// </summary>
public class AvailabilityValidatorTests : IntegrationTestBase
{
    public AvailabilityValidatorTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private async Task<House> SeedHouseWithBookingsAsync(params (string Status, DateOnly CheckIn, DateOnly CheckOut)[] bookings)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var owner = new AppUser { Name = $"Owner {Guid.NewGuid():N}", Email = $"owner-{Guid.NewGuid():N}@example.com", PasswordHash = "x", Role = Roles.Owner, CreatedAt = DateTime.UtcNow };
        var guest = new AppUser { Name = $"Guest {Guid.NewGuid():N}", Email = $"guest-{Guid.NewGuid():N}@example.com", PasswordHash = "x", Role = Roles.Guest, CreatedAt = DateTime.UtcNow };
        var house = new House { Name = $"House {Guid.NewGuid():N}", Description = "d", Location = "l", Capacity = 4, BasePrice = 100m, Currency = "USD", Owner = owner, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };

        foreach (var (status, checkIn, checkOut) in bookings)
        {
            house.Owner = owner;
            db.Bookings.Add(new Booking
            {
                House = house,
                User = guest,
                CheckIn = checkIn,
                CheckOut = checkOut,
                Status = status,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
        }

        if (bookings.Length == 0)
        {
            db.Houses.Add(house);
        }

        await db.SaveChangesAsync();
        return house;
    }

    private async Task<AvailabilityResult> ValidateAsync(int houseId, DateOnly checkIn, DateOnly checkOut)
    {
        using var scope = Factory.Services.CreateScope();
        var validator = scope.ServiceProvider.GetRequiredService<IAvailabilityValidator>();
        return await validator.ValidateAsync(houseId, checkIn, checkOut);
    }

    [Fact]
    public async Task Validate_FreeHouse_ReturnsAvailable()
    {
        var house = await SeedHouseWithBookingsAsync();

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 5));

        Assert.True(result.IsAvailable);
        Assert.Empty(result.ConflictingDates);
    }

    [Fact]
    public async Task Validate_OverlappingPendingBooking_ReturnsUnavailableWithConflictingDates()
    {
        var house = await SeedHouseWithBookingsAsync((BookingStatus.Pending, new DateOnly(2027, 6, 3), new DateOnly(2027, 6, 7)));

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 5));

        Assert.False(result.IsAvailable);
        Assert.Equal([new DateOnly(2027, 6, 3), new DateOnly(2027, 6, 4)], result.ConflictingDates);
    }

    [Fact]
    public async Task Validate_OverlappingConfirmedBooking_ReturnsUnavailable()
    {
        var house = await SeedHouseWithBookingsAsync((BookingStatus.Confirmed, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 10)));

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 8), new DateOnly(2027, 6, 12));

        Assert.False(result.IsAvailable);
        Assert.Equal([new DateOnly(2027, 6, 8), new DateOnly(2027, 6, 9)], result.ConflictingDates);
    }

    [Fact]
    public async Task Validate_OnlyCancelledBookings_DatesAreFree()
    {
        var house = await SeedHouseWithBookingsAsync((BookingStatus.Cancelled, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 10)));

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 10));

        Assert.True(result.IsAvailable);
    }

    [Fact]
    public async Task Validate_CheckInOnCheckOutDayOfAnotherBooking_IsAvailable()
    {
        // The boundary rule: the check-out day is not a night of a stay.
        var house = await SeedHouseWithBookingsAsync((BookingStatus.Confirmed, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 5)));

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 5), new DateOnly(2027, 6, 8));

        Assert.True(result.IsAvailable);
    }

    [Fact]
    public async Task Validate_RangeSpanningMultipleBookings_ReportsAllConflictingNights()
    {
        var house = await SeedHouseWithBookingsAsync(
            (BookingStatus.Pending, new DateOnly(2027, 6, 2), new DateOnly(2027, 6, 4)),
            (BookingStatus.Confirmed, new DateOnly(2027, 6, 6), new DateOnly(2027, 6, 8)));

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 10));

        Assert.False(result.IsAvailable);
        Assert.Equal(
        [
            new DateOnly(2027, 6, 2), new DateOnly(2027, 6, 3),
            new DateOnly(2027, 6, 6), new DateOnly(2027, 6, 7),
        ], result.ConflictingDates);
    }

    [Fact]
    public async Task Validate_BookingsOfOtherHouses_DoNotAffectAvailability()
    {
        var other = await SeedHouseWithBookingsAsync((BookingStatus.Confirmed, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 10)));
        var house = await SeedHouseWithBookingsAsync();

        var result = await ValidateAsync(house.Id, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 10));

        Assert.NotEqual(other.Id, house.Id);
        Assert.True(result.IsAvailable);
    }

    [Fact]
    public async Task Validate_InvalidPeriod_Throws()
    {
        var house = await SeedHouseWithBookingsAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            ValidateAsync(house.Id, new DateOnly(2027, 6, 5), new DateOnly(2027, 6, 5)));
    }
}
