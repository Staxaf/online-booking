using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the user's bookings API: the authenticated user sees only the bookings they
/// created, with house information, dates, guests, price and status, sorted and paginated.
/// </summary>
public class MyBookingsApiTests : IntegrationTestBase
{
    public MyBookingsApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<int> CreateBookingAsync(HttpClient client, int houseId, DateOnly checkIn)
    {
        var response = await client.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(checkIn),
            checkOut = Iso(checkIn.AddDays(2)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        return body.RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task List_ReturnsOnlyTheAuthenticatedUsersBookings()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var alice = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bob = await CreateAuthenticatedClientAsync(Factory, "Guest");

        await CreateBookingAsync(alice, houseId, Today.AddDays(10));
        await CreateBookingAsync(alice, houseId, Today.AddDays(20));
        await CreateBookingAsync(bob, houseId, Today.AddDays(30));

        var aliceList = await alice.GetAsync("/api/bookings");
        var bobList = await bob.GetAsync("/api/bookings");

        Assert.Equal(HttpStatusCode.OK, aliceList.StatusCode);
        var aliceBody = await ReadJsonAsync(aliceList);
        Assert.Equal(2, aliceBody.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, aliceBody.RootElement.GetProperty("items").GetArrayLength());

        var bobBody = await ReadJsonAsync(bobList);
        Assert.Equal(1, bobBody.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task List_UserWithoutBookings_ReturnsEmptyPage()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.GetAsync("/api/bookings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task List_DefaultSorting_NewestFirst()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        await CreateBookingAsync(guest, houseId, Today.AddDays(10));
        await CreateBookingAsync(guest, houseId, Today.AddDays(20));
        await CreateBookingAsync(guest, houseId, Today.AddDays(30));

        var response = await guest.GetAsync("/api/bookings");

        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        // Created in order 10, 20, 30; newest first.
        Assert.Equal(Iso(Today.AddDays(30)), items[0].GetProperty("checkIn").GetString());
        Assert.Equal(Iso(Today.AddDays(20)), items[1].GetProperty("checkIn").GetString());
        Assert.Equal(Iso(Today.AddDays(10)), items[2].GetProperty("checkIn").GetString());
    }

    [Fact]
    public async Task List_SortByCheckInAscending_OrdersByStayDate()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        await CreateBookingAsync(guest, houseId, Today.AddDays(30));
        await CreateBookingAsync(guest, houseId, Today.AddDays(10));
        await CreateBookingAsync(guest, houseId, Today.AddDays(20));

        var response = await guest.GetAsync("/api/bookings?sortBy=checkIn&sortDir=asc");

        var items = (await ReadJsonAsync(response)).RootElement.GetProperty("items");
        Assert.Equal(Iso(Today.AddDays(10)), items[0].GetProperty("checkIn").GetString());
        Assert.Equal(Iso(Today.AddDays(20)), items[1].GetProperty("checkIn").GetString());
        Assert.Equal(Iso(Today.AddDays(30)), items[2].GetProperty("checkIn").GetString());
    }

    [Fact]
    public async Task List_Pagination_ReturnsPages()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        await CreateBookingAsync(guest, houseId, Today.AddDays(10));
        await CreateBookingAsync(guest, houseId, Today.AddDays(20));
        await CreateBookingAsync(guest, houseId, Today.AddDays(30));

        var firstPage = await guest.GetAsync("/api/bookings?page=1&pageSize=2");
        var firstBody = await ReadJsonAsync(firstPage);
        Assert.Equal(2, firstBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(3, firstBody.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, firstBody.RootElement.GetProperty("totalPages").GetInt32());
        Assert.True(firstBody.RootElement.GetProperty("hasNext").GetBoolean());

        var secondPage = await guest.GetAsync("/api/bookings?page=2&pageSize=2");
        var secondBody = await ReadJsonAsync(secondPage);
        Assert.Equal(1, secondBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(secondBody.RootElement.GetProperty("hasNext").GetBoolean());
    }

    [Fact]
    public async Task List_IncludesHouseGuestPriceAndStatusFields()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 80m);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var create = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 2,
            promoCode = "SUMMER",
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var response = await guest.GetAsync("/api/bookings");
        var item = (await ReadJsonAsync(response)).RootElement.GetProperty("items")[0];

        Assert.Equal("Pending", item.GetProperty("status").GetString());
        Assert.Equal(2, item.GetProperty("guests").GetInt32());
        Assert.Equal(160m, item.GetProperty("totalPrice").GetDecimal());

        var house = item.GetProperty("house");
        Assert.Equal(houseId, house.GetProperty("id").GetInt32());
        Assert.True(house.GetProperty("name").GetString()!.Length > 0);

        var guestInfo = item.GetProperty("guest");
        Assert.True(guestInfo.GetProperty("name").GetString()!.Length > 0);

        // Promo code and discount fields are included when a code was used.
        Assert.Equal("SUMMER", item.GetProperty("promoCode").GetString());
        Assert.Equal(0m, item.GetProperty("discountAmount").GetDecimal());
    }

    [Fact]
    public async Task List_Unauthenticated_Returns401()
    {
        var response = await Client.GetAsync("/api/bookings");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_InvalidSorting_Returns400()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.GetAsync("/api/bookings?sortBy=totalPrice");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
