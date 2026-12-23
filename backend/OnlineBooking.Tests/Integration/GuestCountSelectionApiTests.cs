using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the guest count selection in the booking API: the guests field is optional and
/// defaults to a single guest, the value is stored and returned everywhere, and it never
/// changes when the booking status changes.
/// </summary>
public class GuestCountSelectionApiTests : IntegrationTestBase
{
    public GuestCountSelectionApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<int> CreateBookingAsync(HttpClient client, int houseId, int? guests)
    {
        var response = await client.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(13)),
            guests,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Create_WithoutGuests_DefaultsToASingleGuest()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(13)),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("guests").GetInt32());
    }

    [Fact]
    public async Task Create_ExplicitNullGuests_DefaultsToASingleGuest()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var bookingId = await CreateBookingAsync(guest, houseId, guests: null);

        var details = await guest.GetAsync($"/api/bookings/{bookingId}");
        var body = await ReadJsonAsync(details);
        Assert.Equal(1, body.RootElement.GetProperty("guests").GetInt32());
    }

    [Fact]
    public async Task Create_SelectedGuestCount_IsStored()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 5);

        var bookingId = await CreateBookingAsync(guest, houseId, guests: 4);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Bookings.AsNoTracking().FirstAsync(b => b.Id == bookingId);
        Assert.Equal(4, stored.Guests);
    }

    [Fact]
    public async Task GuestCount_IsReturnedInBookingDetailsAndLists()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner, capacity: 5);
        var bookingId = await CreateBookingAsync(guest, houseId, guests: 3);

        var details = await guest.GetAsync($"/api/bookings/{bookingId}");
        Assert.Equal(3, (await ReadJsonAsync(details)).RootElement.GetProperty("guests").GetInt32());

        var list = await guest.GetAsync("/api/bookings");
        var items = (await ReadJsonAsync(list)).RootElement.GetProperty("items");
        Assert.Equal(3, items[0].GetProperty("guests").GetInt32());

        var ownerList = await owner.GetAsync("/api/bookings/owner");
        var ownerItems = (await ReadJsonAsync(ownerList)).RootElement.GetProperty("items");
        Assert.Equal(3, ownerItems[0].GetProperty("guests").GetInt32());
    }

    [Fact]
    public async Task GuestCount_DoesNotChangeOnStatusUpdates()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner, capacity: 5);
        var bookingId = await CreateBookingAsync(guest, houseId, guests: 2);

        // Confirmation leaves the guest count untouched.
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);
        var confirmed = await guest.GetAsync($"/api/bookings/{bookingId}");
        Assert.Equal(2, (await ReadJsonAsync(confirmed)).RootElement.GetProperty("guests").GetInt32());

        // Cancellation leaves it untouched as well.
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);
        var cancelled = await guest.GetAsync($"/api/bookings/{bookingId}");
        var cancelledBody = await ReadJsonAsync(cancelled);
        Assert.Equal("Cancelled", cancelledBody.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, cancelledBody.RootElement.GetProperty("guests").GetInt32());
    }

    [Fact]
    public async Task BookingsStoredEarlier_ReportTheirStoredGuestCount()
    {
        // Bookings that predate the optional field (seeded directly) keep their stored
        // guest count and are handled safely by the responses.
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var guestUser = await db.Users.FirstAsync();
            db.Bookings.Add(new Booking
            {
                HouseId = houseId,
                UserId = guestUser.Id,
                CheckIn = Today.AddDays(20),
                CheckOut = Today.AddDays(23),
                Guests = 4,
                Status = BookingStatus.Pending,
                BaseTotalPrice = 300m,
                DiscountAmount = 0m,
                TotalPrice = 300m,
                Currency = "USD",
                CreatedAt = DateTime.UtcNow.AddDays(-30),
                UpdatedAt = DateTime.UtcNow.AddDays(-30),
            });
            await db.SaveChangesAsync();
        }

        var ownerList = await owner.GetAsync("/api/bookings/owner");
        var items = (await ReadJsonAsync(ownerList)).RootElement.GetProperty("items");
        Assert.Equal(4, items[0].GetProperty("guests").GetInt32());
    }
}
