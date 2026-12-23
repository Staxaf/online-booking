using System.Net;
using System.Net.Http.Json;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Verifies the automatic date blocking for confirmed bookings end to end: confirming a
/// pending booking blocks exactly its dates immediately and without any manual action, the
/// blocked dates appear as occupied in the calendar-related responses, and new bookings
/// overlapping them are rejected.
/// </summary>
public class DateBlockingApiTests : IntegrationTestBase
{
    public DateBlockingApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<int> CreatePendingBookingAsync(HttpClient owner, HttpClient guest, int houseId, DateOnly checkIn, DateOnly checkOut)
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
    public async Task Blocking_ConfirmationBlocksTheCoveredDatesImmediately()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreatePendingBookingAsync(owner, guest, houseId, Today.AddDays(10), Today.AddDays(14));

        // While pending, the covered dates are shown as occupied.
        var before = await ReadCalendarAsync(houseId, Today.AddDays(9), Today.AddDays(15));
        Assert.Equal("occupied", before[Iso(Today.AddDays(10))]);
        Assert.Equal("occupied", before[Iso(Today.AddDays(13))]);
        Assert.Equal("available", before[Iso(Today.AddDays(14))]);

        // The owner confirms; no other action is needed to block the dates.
        var confirm = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        // Immediately after the confirmation the covered dates are blocked.
        var after = await ReadCalendarAsync(houseId, Today.AddDays(9), Today.AddDays(15));
        Assert.Equal("available", after[Iso(Today.AddDays(9))]);
        Assert.Equal("blocked", after[Iso(Today.AddDays(10))]);
        Assert.Equal("blocked", after[Iso(Today.AddDays(13))]);
        Assert.Equal("available", after[Iso(Today.AddDays(14))]);   // check-out day
        Assert.Equal("available", after[Iso(Today.AddDays(15))]);

        // The occupied dates API returns them as occupied.
        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Contains(Iso(Today.AddDays(10)), occupied);
        Assert.Contains(Iso(Today.AddDays(13)), occupied);
        Assert.DoesNotContain(Iso(Today.AddDays(14)), occupied);

        // The available dates API no longer offers them.
        var available = await ReadDatesAsync(
            $"/api/houses/{houseId}/available-dates?from={Iso(Today.AddDays(9))}&to={Iso(Today.AddDays(15))}");
        Assert.DoesNotContain(Iso(Today.AddDays(10)), available);
        Assert.DoesNotContain(Iso(Today.AddDays(13)), available);
        Assert.Contains(Iso(Today.AddDays(14)), available);
        Assert.Contains(Iso(Today.AddDays(15)), available);
    }

    [Fact]
    public async Task Blocking_IsAppliedOnlyToTheDatesOfTheConfirmedBooking()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreatePendingBookingAsync(owner, guest, houseId, Today.AddDays(10), Today.AddDays(13));

        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);

        // Dates outside the confirmed stay stay bookable.
        var calendar = await ReadCalendarAsync(houseId, Today.AddDays(5), Today.AddDays(20));
        Assert.Equal("available", calendar[Iso(Today.AddDays(5))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(9))]);
        Assert.Equal("blocked", calendar[Iso(Today.AddDays(11))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(13))]);  // check-out day
        Assert.Equal("available", calendar[Iso(Today.AddDays(20))]);
    }

    [Fact]
    public async Task Blocking_NewBookingsOverlappingBlockedDates_AreRejected()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreatePendingBookingAsync(owner, guest, houseId, Today.AddDays(10), Today.AddDays(14));
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);

        // Overlapping period: rejected with the conflicting dates.
        var otherGuest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var rejected = await otherGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(12)),
            checkOut = Iso(Today.AddDays(16)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var conflicting = (await ReadJsonAsync(rejected)).RootElement.GetProperty("conflictingDates");
        Assert.Equal(2, conflicting.GetArrayLength());

        // Adjacent period starting on the check-out day: still allowed.
        var accepted = await otherGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(14)),
            checkOut = Iso(Today.AddDays(16)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [Fact]
    public async Task Blocking_StaysConsistentWithSeveralBookingsOfTheSameHouse()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);

        // Two non-overlapping stays, both confirmed, plus one pending request after them.
        var first = await CreatePendingBookingAsync(owner, guest, houseId, Today.AddDays(10), Today.AddDays(13));
        var second = await CreatePendingBookingAsync(owner, guest, houseId, Today.AddDays(15), Today.AddDays(18));
        Assert.True((await owner.PostAsync($"/api/bookings/{first}/confirm", content: null)).IsSuccessStatusCode);
        Assert.True((await owner.PostAsync($"/api/bookings/{second}/confirm", content: null)).IsSuccessStatusCode);

        var otherGuest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        await CreatePendingBookingAsync(owner, otherGuest, houseId, Today.AddDays(20), Today.AddDays(23));

        var calendar = await ReadCalendarAsync(houseId, Today.AddDays(9), Today.AddDays(24));
        Assert.Equal("blocked", calendar[Iso(Today.AddDays(10))]);
        Assert.Equal("blocked", calendar[Iso(Today.AddDays(12))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(13))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(14))]);
        Assert.Equal("blocked", calendar[Iso(Today.AddDays(15))]);
        Assert.Equal("blocked", calendar[Iso(Today.AddDays(17))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(18))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(19))]);
        Assert.Equal("occupied", calendar[Iso(Today.AddDays(20))]);
        Assert.Equal("occupied", calendar[Iso(Today.AddDays(22))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(23))]);
        Assert.Equal("available", calendar[Iso(Today.AddDays(24))]);

        // The occupied dates API returns the union of all active bookings.
        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Contains(Iso(Today.AddDays(10)), occupied);
        Assert.Contains(Iso(Today.AddDays(16)), occupied);
        Assert.Contains(Iso(Today.AddDays(21)), occupied);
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

    private async Task<List<string>> ReadDatesAsync(string uri)
    {
        var response = await Client.GetAsync(uri);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");
        return dates.EnumerateArray().Select(date => date.GetString()!).ToList();
    }
}
