using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Verifies the automatic availability release after booking cancellation: the released
/// dates disappear from the occupied dates and calendar responses, become bookable again
/// through the standard creation flow, and the release is atomic with the status change.
/// </summary>
public class AvailabilityReleaseApiTests : IntegrationTestBase
{
    public AvailabilityReleaseApiTests(CustomWebApplicationFactory factory)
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

    [Fact]
    public async Task Release_AfterOwnerCancellation_DatesDisappearFromCalendarAndOccupiedDates()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        var cancel = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        // The calendar shows every released date as available again.
        var calendar = await ReadCalendarAsync(houseId, Today.AddDays(9), Today.AddDays(15));
        Assert.All(calendar.Values, status => Assert.Equal("available", status));

        // The occupied dates response no longer lists them.
        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Empty(occupied);
    }

    [Fact]
    public async Task Release_ReleasedDatesAreBookableAgainThroughTheCreationFlow()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        // The standard booking creation flow accepts the released period again.
        var otherGuest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var rebooked = await otherGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(14)),
            guests = 2,
        });

        Assert.Equal(HttpStatusCode.Created, rebooked.StatusCode);
    }

    [Fact]
    public async Task Release_IsAtomicWithTheStatusChange()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        // After one operation the status and all availability views agree: no partial state.
        var details = await guest.GetAsync($"/api/bookings/{bookingId}");
        var body = await ReadJsonAsync(details);
        Assert.Equal("Cancelled", body.RootElement.GetProperty("status").GetString());

        var calendar = await ReadCalendarAsync(houseId, Today.AddDays(10), Today.AddDays(13));
        Assert.All(calendar.Values, status => Assert.Equal("available", status));

        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Empty(occupied);

        var available = await ReadDatesAsync(
            $"/api/houses/{houseId}/available-dates?from={Iso(Today.AddDays(10))}&to={Iso(Today.AddDays(13))}");
        Assert.Equal(4, available.Count);
    }

    [Fact]
    public async Task Release_GuestCancellationThroughTheSharedFlow_AlsoReleasesTheDates()
    {
        // The guest cancellation endpoint arrives with the user cancellation task; the
        // shared cancellation flow it will use already releases the dates for guest actors.
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(14));

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<IBookingCancellationService>();
            var booking = await db.Bookings.Include(b => b.House).FirstAsync(b => b.Id == bookingId);
            Assert.True((await service.CancelAsync(booking, booking.UserId)).Success);
        }

        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.Empty(occupied);
    }

    [Fact]
    public async Task Release_OnlyTheDatesOfTheCancelledBookingAreReleased()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var first = await CreateBookingAsync(guest, houseId, Today.AddDays(10), Today.AddDays(13));
        var second = await CreateBookingAsync(guest, houseId, Today.AddDays(15), Today.AddDays(18));

        Assert.True((await owner.PostAsync($"/api/bookings/{first}/cancel", content: null)).IsSuccessStatusCode);

        // The other booking keeps its dates occupied.
        var occupied = await ReadDatesAsync($"/api/houses/{houseId}/occupied-dates");
        Assert.DoesNotContain(Iso(Today.AddDays(10)), occupied);
        Assert.DoesNotContain(Iso(Today.AddDays(12)), occupied);
        Assert.Contains(Iso(Today.AddDays(15)), occupied);
        Assert.Contains(Iso(Today.AddDays(17)), occupied);
        _ = second;
    }
}
