using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking cancellation by users: the guest who created a booking can cancel
/// it themselves, other users cannot, and the covered dates are released.
/// </summary>
public class UserCancellationApiTests : IntegrationTestBase
{
    public UserCancellationApiTests(CustomWebApplicationFactory factory)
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

    [Fact]
    public async Task UserCancelsOwnPendingBooking_DatesAreReleased()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        var response = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Cancelled", body.RootElement.GetProperty("status").GetString());

        // The dates are free again and can be booked by someone else.
        var occupied = await Client.GetAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Equal(0, (await ReadJsonAsync(occupied)).RootElement.GetProperty("dates").GetArrayLength());

        var otherGuest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var rebooked = await otherGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(14)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, rebooked.StatusCode);
    }

    [Fact]
    public async Task UserCancelsOwnConfirmedBooking()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);

        var response = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Cancelled", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task UserCannotCancelBookingsOfOtherUsers()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var alice = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bob = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(alice, houseId, Today.AddDays(10), Today.AddDays(12));

        var response = await bob.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("booking guest", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UserCannotCancelTwice()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        Assert.True((await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        var second = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task OwnerCanStillCancelTheSameBooking()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        var response = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UserCancel_UnknownBooking_Returns404()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsync("/api/bookings/999999/cancel", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UserCancel_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsync("/api/bookings/1/cancel", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
