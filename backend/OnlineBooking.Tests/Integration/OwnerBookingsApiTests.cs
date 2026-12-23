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
/// Tests of the owner's bookings API: owners see the bookings of their houses only, with
/// status and house filters, sorting and pagination.
/// </summary>
public class OwnerBookingsApiTests : IntegrationTestBase
{
    public OwnerBookingsApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<int> CreateBookingAsync(HttpClient guest, int houseId, DateOnly checkIn)
    {
        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(checkIn),
            checkOut = Iso(checkIn.AddDays(2)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).RootElement.GetProperty("id").GetInt32();
    }

    private async Task SetStatusAsync(int bookingId, string target, int actorUserId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IBookingStatusService>();
        var booking = await db.Bookings.Include(b => b.House).FirstAsync(b => b.Id == bookingId);
        var result = await service.TransitionAsync(booking, target, actorUserId);
        Assert.True(result.Success, result.Message);
    }

    private async Task<int> OwnerIdOfAsync(int houseId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Houses.Where(h => h.Id == houseId).Select(h => h.OwnerId).FirstAsync();
    }

    [Fact]
    public async Task OwnerList_ReturnsOnlyBookingsOfOwnHouses()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var otherOwner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var firstHouse = await CreateHouseAsync(owner);
        var secondHouse = await CreateHouseAsync(owner);
        var foreignHouse = await CreateHouseAsync(otherOwner);

        await CreateBookingAsync(guest, firstHouse, Today.AddDays(10));
        await CreateBookingAsync(guest, secondHouse, Today.AddDays(20));
        await CreateBookingAsync(guest, foreignHouse, Today.AddDays(30));

        var response = await owner.GetAsync("/api/bookings/owner");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task OwnerList_WithStatusFilter_ReturnsMatchingBookings()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);
        var ownerId = await OwnerIdOfAsync(houseId);

        var pendingId = await CreateBookingAsync(guest, houseId, Today.AddDays(10));
        var confirmedId = await CreateBookingAsync(guest, houseId, Today.AddDays(20));
        await CreateBookingAsync(guest, houseId, Today.AddDays(30));

        await SetStatusAsync(confirmedId, BookingStatus.Confirmed, ownerId);
        await SetStatusAsync(pendingId, BookingStatus.Cancelled, ownerId);

        var response = await owner.GetAsync("/api/bookings/owner?status=Confirmed");

        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal("Confirmed", body.RootElement.GetProperty("items")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task OwnerList_WithHouseFilter_ReturnsBookingsOfThatHouseOnly()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var firstHouse = await CreateHouseAsync(owner);
        var secondHouse = await CreateHouseAsync(owner);

        await CreateBookingAsync(guest, firstHouse, Today.AddDays(10));
        await CreateBookingAsync(guest, firstHouse, Today.AddDays(20));
        await CreateBookingAsync(guest, secondHouse, Today.AddDays(30));

        var response = await owner.GetAsync($"/api/bookings/owner?houseId={firstHouse}");

        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("totalItems").GetInt32());
        foreach (var item in body.RootElement.GetProperty("items").EnumerateArray())
        {
            Assert.Equal(firstHouse, item.GetProperty("house").GetProperty("id").GetInt32());
        }
    }

    [Fact]
    public async Task OwnerList_FilterByHouseOfAnotherOwner_ReturnsEmpty()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var otherOwner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var foreignHouse = await CreateHouseAsync(otherOwner);
        await CreateBookingAsync(guest, foreignHouse, Today.AddDays(10));

        var response = await owner.GetAsync($"/api/bookings/owner?houseId={foreignHouse}");

        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task OwnerList_IncludesGuestInfoAndIsSortedNewestFirst()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);

        await CreateBookingAsync(guest, houseId, Today.AddDays(10));
        await CreateBookingAsync(guest, houseId, Today.AddDays(20));

        var response = await owner.GetAsync("/api/bookings/owner");

        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(Iso(Today.AddDays(20)), items[0].GetProperty("checkIn").GetString());
        Assert.Equal(Iso(Today.AddDays(10)), items[1].GetProperty("checkIn").GetString());
        Assert.True(items[0].GetProperty("guest").GetProperty("name").GetString()!.Length > 0);
    }

    [Fact]
    public async Task OwnerList_Pagination_ReturnsPages()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);

        await CreateBookingAsync(guest, houseId, Today.AddDays(10));
        await CreateBookingAsync(guest, houseId, Today.AddDays(20));
        await CreateBookingAsync(guest, houseId, Today.AddDays(30));

        var response = await owner.GetAsync("/api/bookings/owner?page=1&pageSize=2");

        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(3, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task OwnerList_NoBookings_ReturnsEmptyPage()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await owner.GetAsync("/api/bookings/owner");

        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task OwnerList_GuestRole_Returns403()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.GetAsync("/api/bookings/owner");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OwnerList_Unauthenticated_Returns401()
    {
        var response = await Client.GetAsync("/api/bookings/owner");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OwnerList_InvalidStatus_Returns400()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await owner.GetAsync("/api/bookings/owner?status=Whatever");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
