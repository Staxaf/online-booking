using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Seeds a house (with its owner and a guest) and optionally bookings of that house directly
/// into the database, for tests of availability and booking behaviour that runs before the
/// booking creation API exists or needs precise booking states.
/// </summary>
internal static class BookingSeed
{
    public static async Task<House> SeedHouseWithBookingsAsync(
        CustomWebApplicationFactory factory,
        params (string Status, DateOnly CheckIn, DateOnly CheckOut)[] bookings)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var owner = new AppUser
        {
            Name = $"Owner {Guid.NewGuid():N}",
            Email = $"owner-{Guid.NewGuid():N}@example.com",
            PasswordHash = "not-a-real-hash",
            Role = Roles.Owner,
            CreatedAt = DateTime.UtcNow,
        };
        var guest = new AppUser
        {
            Name = $"Guest {Guid.NewGuid():N}",
            Email = $"guest-{Guid.NewGuid():N}@example.com",
            PasswordHash = "not-a-real-hash",
            Role = Roles.Guest,
            CreatedAt = DateTime.UtcNow,
        };
        var house = new House
        {
            Name = $"House {Guid.NewGuid():N}",
            Description = "A house created by the test setup.",
            Location = "Test Location 1",
            Capacity = 4,
            BasePrice = 95.5m,
            Currency = "USD",
            Owner = owner,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        if (bookings.Length == 0)
        {
            db.Houses.Add(house);
        }
        else
        {
            foreach (var (status, checkIn, checkOut) in bookings)
            {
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
        }

        await db.SaveChangesAsync();
        return house;
    }

    /// <summary>
    /// Adds a booking of an existing house directly to the database, for tests that need a
    /// precise booking state on a house created through the API (filters, reviews).
    /// </summary>
    public static async Task SeedBookingForHouseAsync(
        CustomWebApplicationFactory factory,
        int houseId,
        string status,
        DateOnly checkIn,
        DateOnly checkOut)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var guest = new AppUser
        {
            Name = $"Guest {Guid.NewGuid():N}",
            Email = $"guest-{Guid.NewGuid():N}@example.com",
            PasswordHash = "not-a-real-hash",
            Role = Roles.Guest,
            CreatedAt = DateTime.UtcNow,
        };

        db.Bookings.Add(new Booking
        {
            HouseId = houseId,
            User = guest,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Adds a booking of an existing house for a registered user (looked up by e-mail)
    /// directly to the database, for tests that need a booking belonging to an account
    /// created through the API — for example completed stays for reviews and ratings.
    /// </summary>
    public static async Task<int> SeedBookingForUserAsync(
        CustomWebApplicationFactory factory,
        int houseId,
        string guestEmail,
        string status,
        DateOnly checkIn,
        DateOnly checkOut)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = await db.Users.FirstAsync(user => user.Email == guestEmail);
        var booking = new Booking
        {
            HouseId = houseId,
            UserId = user.Id,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking.Id;
    }
}
