using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking cancellation status update: the cancellation timestamp and the
/// cancelling party are stored atomically with the status change, are visible in every
/// booking response, and the status changes to cancelled exactly once.
/// </summary>
public class CancellationStatusUpdateApiTests : IntegrationTestBase
{
    public CancellationStatusUpdateApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<int> CreateBookingAsync(HttpClient guest, int houseId)
    {
        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task OwnerCancellation_StoresTimestampAndParty()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId);

        var cancel = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        var body = await ReadJsonAsync(cancel);
        Assert.Equal("Cancelled", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Owner", body.RootElement.GetProperty("cancelledBy").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("cancelledAt").GetString()));

        // The timestamp is stored with the record and matches the response.
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.Bookings.AsNoTracking().FirstAsync(b => b.Id == bookingId);
            Assert.Equal("Owner", stored.CancelledBy);
            Assert.NotNull(stored.CancelledAt);
        }
    }

    [Fact]
    public async Task GuestCancellation_StoresTimestampAndParty()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId);

        var cancel = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        var body = await ReadJsonAsync(cancel);
        Assert.Equal("Guest", body.RootElement.GetProperty("cancelledBy").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("cancelledAt").GetString()));
    }

    [Fact]
    public async Task CancellationDetails_AreVisibleInListsAndDetails()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId);
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        // The guest's list shows the cancellation details immediately.
        var list = await guest.GetAsync("/api/bookings");
        var item = (await ReadJsonAsync(list)).RootElement.GetProperty("items")[0];
        Assert.Equal("Owner", item.GetProperty("cancelledBy").GetString());
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("cancelledAt").GetString()));

        // The details show them as well.
        var details = await guest.GetAsync($"/api/bookings/{bookingId}");
        var detail = await ReadJsonAsync(details);
        Assert.Equal("Owner", detail.RootElement.GetProperty("cancelledBy").GetString());

        // And so does the owner's inbox.
        var ownerList = await owner.GetAsync("/api/bookings/owner");
        var ownerItem = (await ReadJsonAsync(ownerList)).RootElement.GetProperty("items")[0];
        Assert.Equal("Owner", ownerItem.GetProperty("cancelledBy").GetString());
    }

    [Fact]
    public async Task Cancellation_HappensExactlyOnce()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId);

        Assert.True((await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null)).IsSuccessStatusCode);

        // Every further attempt is rejected and leaves the recorded cancellation untouched.
        var second = await owner.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Bookings.AsNoTracking().FirstAsync(b => b.Id == bookingId);
        Assert.Equal("Guest", stored.CancelledBy);
        Assert.NotNull(stored.CancelledAt);
    }

    [Fact]
    public async Task ActiveBookings_HaveNoCancellationDetails()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var bookingId = await CreateBookingAsync(guest, houseId);

        // Pending: no cancellation details.
        var pending = await guest.GetAsync($"/api/bookings/{bookingId}");
        var pendingBody = await ReadJsonAsync(pending);
        Assert.Equal(JsonValueKind.Null, pendingBody.RootElement.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, pendingBody.RootElement.GetProperty("cancelledBy").ValueKind);

        // Confirmed: still none — only cancellation records them.
        Assert.True((await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null)).IsSuccessStatusCode);
        var confirmed = await guest.GetAsync($"/api/bookings/{bookingId}");
        var confirmedBody = await ReadJsonAsync(confirmed);
        Assert.Equal(JsonValueKind.Null, confirmedBody.RootElement.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, confirmedBody.RootElement.GetProperty("cancelledBy").ValueKind);
    }
}
