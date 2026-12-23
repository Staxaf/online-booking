using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the guest capacity validation during booking creation: the number of guests is a
/// positive integer and may not exceed the capacity of the booked house, with the maximum in
/// the error message.
/// </summary>
public class GuestCapacityValidationApiTests : IntegrationTestBase
{
    public GuestCapacityValidationApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    [Fact]
    public async Task Create_GuestsAboveHouseCapacity_Returns400WithMaximumInMessage()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 3);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 4,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var message = body.RootElement.GetProperty("errors").GetProperty("guests")[0].GetString();
        Assert.Contains("at most 3 guests", message);
    }

    [Fact]
    public async Task Create_GuestsWithinHouseCapacity_AreAccepted()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 3);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 3,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Create_ZeroOrNegativeGuests_AreRejected(int guests)
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 4);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("guests").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_CapacityIsReadFromCurrentHouseData()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner, capacity: 4);

        // Four guests are fine while the house accommodates four.
        var accepted = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 4,
        });
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);

        // The owner lowers the capacity; the limit of new bookings follows immediately.
        var update = await owner.PutAsJsonAsync($"/api/houses/{houseId}", new { capacity = 2 });
        Assert.True(update.IsSuccessStatusCode);

        var rejected = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(20)),
            checkOut = Iso(Today.AddDays(22)),
            guests = 4,
        });

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var body = await ReadJsonAsync(rejected);
        Assert.Contains("at most 2 guests", body.RootElement.GetProperty("errors").GetProperty("guests")[0].GetString());
    }

    [Fact]
    public async Task Create_CapacityError_CarriesMachineReadableMaximum()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 3);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 4,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(3, body.RootElement.GetProperty("maxGuests").GetInt32());
    }

    [Fact]
    public async Task Create_MaximumReflectsTheCurrentHouseCapacity()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner, capacity: 5);

        var update = await owner.PutAsJsonAsync($"/api/houses/{houseId}", new { capacity = 2 });
        Assert.True(update.IsSuccessStatusCode);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 3,
        });

        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("maxGuests").GetInt32());
        Assert.Contains("at most 2 guests", body.RootElement.GetProperty("errors").GetProperty("guests")[0].GetString());
    }

    [Fact]
    public async Task Create_DefaultSingleGuest_FitsEvenTheSmallestHouse()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 1);

        // The default of one guest always fits the minimum capacity of a house.
        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, (await ReadJsonAsync(response)).RootElement.GetProperty("guests").GetInt32());
    }

    [Fact]
    public async Task Create_AtTheExactCapacityBoundary_IsAccepted()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 6);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 6,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_OneAboveTheExactCapacityBoundary_IsRejected()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), capacity: 6);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 7,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(6, (await ReadJsonAsync(response)).RootElement.GetProperty("maxGuests").GetInt32());
    }
}
