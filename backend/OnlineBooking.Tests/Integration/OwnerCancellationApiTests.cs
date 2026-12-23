using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking cancellation by the house owner: only the owner cancels bookings of
/// their houses, pending and confirmed bookings can be cancelled, and the covered dates are
/// released automatically so the guest sees the new status.
/// </summary>
public class OwnerCancellationApiTests : IntegrationTestBase
{
    public OwnerCancellationApiTests(CustomWebApplicationFactory factory)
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
    public async Task Cancel_ByHouseOwner_ReleasesTheDates()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        var response = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Cancelled", body.RootElement.GetProperty("status").GetString());

        // The dates are no longer occupied...
        var occupied = await Client.GetAsync($"/api/houses/{houseId}/occupied-dates");
        var occupiedDates = (await ReadJsonAsync(occupied)).RootElement.GetProperty("dates");
        Assert.Equal(0, occupiedDates.GetArrayLength());

        // ...and another guest can book the same period right away.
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
    public async Task Cancel_ConfirmedBooking_AlsoReleasesTheDates()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);

        var response = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var available = await Client.GetAsync(
            $"/api/houses/{houseId}/available-dates?from={Iso(Today.AddDays(10))}&to={Iso(Today.AddDays(13))}");
        var availableDates = (await ReadJsonAsync(available)).RootElement.GetProperty("dates");
        Assert.Equal(4, availableDates.GetArrayLength());
    }

    [Fact]
    public async Task Cancel_AlreadyCancelledBooking_Returns409()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        var first = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.Contains("already cancelled", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cancel_ByUninvolvedUser_Returns403()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));
        var stranger = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await stranger.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_ByAnotherOwner_Returns403()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));
        var otherOwner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await otherOwner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_CancelledStatusIsVisibleToTheGuest()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(12));

        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        // The guest immediately sees the cancelled status in their bookings list.
        var list = await guest.GetAsync("/api/bookings");
        var items = (await ReadJsonAsync(list)).RootElement.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("Cancelled", items[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Cancel_UnknownBooking_Returns404()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await owner.PostAsync("/api/bookings/999999/cancel", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsync("/api/bookings/1/cancel", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
