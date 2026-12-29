using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking confirmation by the house owner: only the owner confirms, only
/// pending bookings can be confirmed, availability is re-checked, and the covered dates are
/// blocked automatically after confirmation.
/// </summary>
public class BookingConfirmationApiTests : IntegrationTestBase
{
    public BookingConfirmationApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<int> CreateBookingAsync(HttpClient guest, int houseId, DateOnly checkIn, DateOnly checkOut)
    {
        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(checkIn),
            checkOut = Iso(checkOut),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).RootElement.GetProperty("id").GetInt32();
    }

    /// <summary>
    /// Inserts a booking directly into the database. The creation API rejects overlapping
    /// periods, so scenarios with overlapping pending bookings (which the confirmation
    /// re-check guards against) are seeded here.
    /// </summary>
    private async Task<int> SeedBookingAsync(int houseId, string status, DateOnly checkIn, DateOnly checkOut)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OnlineBooking.Api.Data.AppDbContext>();
        var guest = new OnlineBooking.Api.Models.AppUser
        {
            Name = $"Guest {Guid.NewGuid():N}",
            Email = $"guest-{Guid.NewGuid():N}@example.com",
            PasswordHash = "not-a-real-hash",
            Role = OnlineBooking.Api.Auth.Roles.Guest,
            CreatedAt = DateTime.UtcNow,
        };
        var booking = new Booking
        {
            HouseId = houseId,
            User = guest,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Guests = 1,
            Status = status,
            BaseTotalPrice = 100m,
            DiscountAmount = 0m,
            TotalPrice = 100m,
            Currency = "USD",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking.Id;
    }

    [Fact]
    public async Task Confirm_ByHouseOwner_ConfirmsPendingBookingAndBlocksDates()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        var response = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Confirmed", body.RootElement.GetProperty("status").GetString());

        // The covered dates are blocked automatically and visible as such in the calendar.
        var calendar = await Client.GetAsync(
            $"/api/houses/{houseId}/availability-calendar?from={Iso(Today.AddDays(10))}&to={Iso(Today.AddDays(13))}");
        var dates = (await ReadJsonAsync(calendar)).RootElement.GetProperty("dates");
        foreach (var date in dates.EnumerateArray())
        {
            Assert.Equal("blocked", date.GetProperty("status").GetString());
        }

        // A new booking for the same period is rejected.
        var otherGuest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var rejected = await otherGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(11)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
    }

    [Fact]
    public async Task Confirm_ByBookingGuest_Returns403()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        var response = await guest.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Confirm_ByAnotherOwner_Returns403()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));
        var otherOwner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await otherOwner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Confirm_AlreadyConfirmedBooking_Returns409()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        var first = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.Contains("pending", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_CancelledBooking_Returns409()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        // The guest cancels their own booking, then the owner tries to confirm it.
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OnlineBooking.Api.Data.AppDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<OnlineBooking.Api.Services.IBookingStatusService>();
            var booking = await db.Bookings.Include(b => b.House).FirstAsync(b => b.Id == bookingId);
            Assert.True((await service.TransitionAsync(booking, BookingStatus.Cancelled, booking.UserId)).Success);
        }

        var response = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("pending", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_DatesTakenByAnotherConfirmedBooking_Returns409()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);

        // Two overlapping pending requests (seeded directly: the creation API rejects
        // overlapping periods, and the confirmation re-check guards against data that got
        // in anyway).
        var firstId = await SeedBookingAsync(houseId, BookingStatus.Pending, Today.AddDays(10), Today.AddDays(14));
        var secondId = await SeedBookingAsync(houseId, BookingStatus.Pending, Today.AddDays(12), Today.AddDays(16));
        Assert.NotEqual(firstId, secondId);

        // The first can be confirmed.
        var firstConfirm = await owner.PostAsync($"/api/bookings/{firstId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, firstConfirm.StatusCode);

        // The second cannot: its dates now overlap a confirmed booking.
        var secondConfirm = await owner.PostAsync($"/api/bookings/{secondId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.Conflict, secondConfirm.StatusCode);
        var body = await ReadJsonAsync(secondConfirm);
        Assert.Contains("another confirmed booking", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);

        // The second booking stays pending.
        var details = await owner.GetAsync($"/api/bookings/{secondId}");
        var detailsBody = await ReadJsonAsync(details);
        Assert.Equal("Pending", detailsBody.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Confirm_OverlappingPendingBooking_DoesNotBlockConfirmation()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);

        var firstId = await SeedBookingAsync(houseId, BookingStatus.Pending, Today.AddDays(10), Today.AddDays(14));
        var secondId = await SeedBookingAsync(houseId, BookingStatus.Pending, Today.AddDays(12), Today.AddDays(16));

        // Pending requests do not block a confirmation: confirming the second one succeeds
        // even though the first is still pending.
        var response = await owner.PostAsync($"/api/bookings/{secondId}/confirm", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // And now the first one can no longer be confirmed.
        var rejected = await owner.PostAsync($"/api/bookings/{firstId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
    }

    [Fact]
    public async Task Confirm_UnknownBooking_Returns404()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await owner.PostAsync("/api/bookings/999999/confirm", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Confirm_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsync("/api/bookings/1/confirm", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
