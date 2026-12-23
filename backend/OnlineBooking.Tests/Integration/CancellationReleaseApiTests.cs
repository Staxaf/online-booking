using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Regression suite of the automatic date release after cancellation for both cancellation
/// paths — the house owner and the booking guest: released dates disappear from every
/// availability view, become bookable again through the standard creation flow, and the
/// release stays atomic with the status change.
/// </summary>
public class CancellationReleaseApiTests : IntegrationTestBase
{
    public CancellationReleaseApiTests(CustomWebApplicationFactory factory)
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

    private async Task<List<string>> ReadDatesAsync(string uri)
    {
        var response = await Client.GetAsync(uri);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");
        return dates.EnumerateArray().Select(date => date.GetString()!).ToList();
    }

    private async Task<Dictionary<string, string>> ReadCalendarAsync(int houseId, DateOnly from, DateOnly to)
    {
        var response = await Client.GetAsync(
            $"/api/houses/{houseId}/availability-calendar?from={Iso(from)}&to={Iso(to)}");
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");
        return dates.EnumerateArray().ToDictionary(
            date => date.GetProperty("date").GetString()!,
            date => date.GetProperty("status").GetString()!);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("guest")]
    public async Task Release_EveryCancellationPath_FreesAndReopensThePeriod(string path)
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        var cancel = path == "owner"
            ? await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)
            : await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        // The released dates are bookable again through the standard creation flow.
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

    [Theory]
    [InlineData("owner")]
    [InlineData("guest")]
    public async Task Release_EveryCancellationPath_DisappearsFromAllAvailabilityViews(string path)
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);

        var cancel = path == "owner"
            ? await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)
            : await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        // Calendar: every date is available again.
        var calendar = await ReadCalendarAsync(houseId, Today.AddDays(9), Today.AddDays(15));
        Assert.All(calendar.Values, status => Assert.Equal("available", status));

        // Occupied dates: none left.
        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Empty(occupied);

        // Available dates: the whole period is offered again.
        var available = await ReadDatesAsync(
            $"/api/houses/{houseId}/available-dates?from={Iso(Today.AddDays(10))}&to={Iso(Today.AddDays(13))}");
        Assert.Equal(4, available.Count);
    }

    [Fact]
    public async Task Release_IsRepeatedConsistently_WhenDatesAreRebookedAndCancelledAgain()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var alice = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bob = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);

        // Alice books and cancels.
        var first = await CreateBookingAsync(alice, houseId, Today.AddDays(10), Today.AddDays(14));
        Assert.True((await alice.PostAsync($"/api/bookings/{first}/cancel", content: null)).IsSuccessStatusCode);

        // Bob books the released period.
        var second = await CreateBookingAsync(bob, houseId, Today.AddDays(10), Today.AddDays(14));

        // While Bob's booking is active, Alice cannot book the same dates...
        var rejected = await alice.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(11)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);

        // ...but after Bob cancels, she can.
        Assert.True((await bob.PostAsync($"/api/bookings/{second}/cancel", content: null)).IsSuccessStatusCode);
        var accepted = await alice.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(11)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [Fact]
    public async Task Release_GuestCancelsConfirmedBooking_DatesAreFreedAtomically()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);

        Assert.True((await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        // One operation changed the status and freed the dates together: all views agree.
        var details = await guest.GetAsync($"/api/bookings/{bookingId}");
        Assert.Equal("Cancelled", (await ReadJsonAsync(details)).RootElement.GetProperty("status").GetString());

        var calendar = await ReadCalendarAsync(houseId, Today.AddDays(10), Today.AddDays(13));
        Assert.All(calendar.Values, status => Assert.Equal("available", status));

        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Empty(occupied);
    }

    [Fact]
    public async Task Release_WithSeveralBookings_OnlyTheCancelledOnesDatesAreFreed()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var alice = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bob = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);

        var cancelled = await CreateBookingAsync(alice, houseId, Today.AddDays(10), Today.AddDays(13));
        var active = await CreateBookingAsync(bob, houseId, Today.AddDays(15), Today.AddDays(18));

        // Alice cancels her own booking; Bob's keeps its dates.
        Assert.True((await alice.PostAsync($"/api/bookings/{cancelled}/cancel", content: null)).IsSuccessStatusCode);

        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.DoesNotContain(Iso(Today.AddDays(10)), occupied);
        Assert.DoesNotContain(Iso(Today.AddDays(12)), occupied);
        Assert.Contains(Iso(Today.AddDays(15)), occupied);
        Assert.Contains(Iso(Today.AddDays(17)), occupied);
        _ = active;
    }
}
