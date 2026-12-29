using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for submitting numerical house ratings (KAN-71).
/// </summary>
public class HouseRatingSubmissionApiTests : IntegrationTestBase
{
    public HouseRatingSubmissionApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(int HouseId, HttpClient Guest, int BookingId)> SeedCompletedStayAsync(
        CustomWebApplicationFactory factory,
        string status = "Confirmed",
        DateOnly? checkOut = null)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Ratable House");
        var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var bookingId = await BookingSeed.SeedBookingForUserAsync(
            factory, houseId, email, status, checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-6),
            checkOut: checkOut ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3));
        return (houseId, guest, bookingId);
    }

    private static async Task<int> CountRatingsAsync(CustomWebApplicationFactory factory, int houseId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.HouseRatings.CountAsync(rating => rating.HouseId == houseId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public async Task Create_WithCompletedStay_SavesTheRating(int value)
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(houseId, body.RootElement.GetProperty("houseId").GetInt32());
        Assert.Equal(value, body.RootElement.GetProperty("value").GetInt32());
        Assert.True(body.RootElement.GetProperty("createdAt").GetDateTime() <= DateTime.UtcNow);
        Assert.Equal(1, await CountRatingsAsync(factory, houseId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public async Task Create_ValueOutsideTheAllowedRange_IsRejected(int value)
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(System.Text.Json.JsonValueKind.Undefined,
            body.RootElement.GetProperty("errors").GetProperty("value").ValueKind);
        Assert.Equal(0, await CountRatingsAsync(factory, houseId));
    }

    [Fact]
    public async Task Create_MissingValue_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/houses/1/ratings", new
        {
            bookingId = 1,
            value = 5,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Cancelled")]
    public async Task Create_NotConfirmedBooking_IsRejected(string status)
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory, status: status);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value = 4,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("Only completed stays", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Create_ConfirmedButFutureStay_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(
            factory, checkOut: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10));

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value = 4,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_BookingOfAnotherUser_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _, bookingId) = await SeedCompletedStayAsync(factory);
        var (otherGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await otherGuest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value = 4,
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_DuplicateRatingForTheSameBooking_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var first = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value = 5,
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId,
            value = 3,
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.Contains("already been rated", body.RootElement.GetProperty("message").GetString());
        Assert.Equal(1, await CountRatingsAsync(factory, houseId));
    }

    [Fact]
    public async Task Create_NonExistingHouse_Returns404()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/houses/999999/ratings", new
        {
            bookingId = 1,
            value = 4,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_NonExistingBooking_Returns404()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
        {
            bookingId = 999999,
            value = 4,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
