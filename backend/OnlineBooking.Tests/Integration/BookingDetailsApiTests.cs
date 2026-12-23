using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking details API: the booking guest and the owner of the booked house see
/// the complete booking; everyone else is rejected.
/// </summary>
public class BookingDetailsApiTests : IntegrationTestBase
{
    public BookingDetailsApiTests(CustomWebApplicationFactory factory)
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
            guests = 2,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Details_BookingCreator_CanViewTheBooking()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 90m);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bookingId = await CreateBookingAsync(guest, houseId);

        var response = await guest.GetAsync($"/api/bookings/{bookingId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(bookingId, body.RootElement.GetProperty("id").GetInt32());
        Assert.Equal("Pending", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("guests").GetInt32());
        Assert.Equal(270m, body.RootElement.GetProperty("totalPrice").GetDecimal());
        Assert.Equal(houseId, body.RootElement.GetProperty("house").GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Details_HouseOwner_CanViewTheBookingWithGuestInfo()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bookingId = await CreateBookingAsync(guest, houseId);

        var response = await owner.GetAsync($"/api/bookings/{bookingId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var guestInfo = body.RootElement.GetProperty("guest");
        Assert.True(guestInfo.GetProperty("name").GetString()!.Length > 0);
    }

    [Fact]
    public async Task Details_OtherUser_Receives403()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bookingId = await CreateBookingAsync(guest, houseId);
        var stranger = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await stranger.GetAsync($"/api/bookings/{bookingId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Details_OwnerOfAnotherHouse_Receives403()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var bookingId = await CreateBookingAsync(guest, houseId);
        var otherOwner = await CreateAuthenticatedClientAsync(Factory, "Owner");

        var response = await otherOwner.GetAsync($"/api/bookings/{bookingId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Details_UnknownBooking_Returns404()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.GetAsync("/api/bookings/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not found", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Details_Unauthenticated_Returns401()
    {
        var response = await Client.GetAsync("/api/bookings/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
