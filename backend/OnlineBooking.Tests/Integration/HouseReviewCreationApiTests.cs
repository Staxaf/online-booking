using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for submitting house reviews (KAN-70).
/// </summary>
public class HouseReviewCreationApiTests : IntegrationTestBase
{
    public HouseReviewCreationApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(int HouseId, HttpClient Guest, int BookingId)> SeedCompletedStayAsync(
        CustomWebApplicationFactory factory,
        string status = "Confirmed",
        DateOnly? checkOut = null)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Reviewable House");
        var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var bookingId = await BookingSeed.SeedBookingForUserAsync(
            factory, houseId, email, status, checkOut: checkOut ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3), checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-6));
        return (houseId, guest, bookingId);
    }

    private static async Task<int> CountReviewsAsync(CustomWebApplicationFactory factory, int houseId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.HouseReviews.CountAsync(review => review.HouseId == houseId);
    }

    [Fact]
    public async Task Create_WithCompletedStay_SavesTheReview()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "  A wonderful stay — spotless and calm.  ",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(houseId, body.RootElement.GetProperty("houseId").GetInt32());
        Assert.Equal("A wonderful stay — spotless and calm.", body.RootElement.GetProperty("comment").GetString());
        var author = body.RootElement.GetProperty("author");
        Assert.True(author.GetProperty("id").GetInt32() > 0);
        Assert.False(string.IsNullOrWhiteSpace(author.GetProperty("name").GetString()));
        Assert.True(body.RootElement.GetProperty("createdAt").GetDateTime() <= DateTime.UtcNow);

        // The review is stored in the database, tied to the house and the user.
        Assert.Equal(1, await CountReviewsAsync(factory, houseId));
    }

    [Fact]
    public async Task Create_CheckOutDayToday_IsACompletedStay()
    {
        using var factory = new CustomWebApplicationFactory();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(
            factory, checkOut: today);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "We left this morning — lovely place.",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/houses/1/reviews", new
        {
            bookingId = 1,
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutAnyBooking_ReturnsError()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        // The guest has no booking of this house at all.
        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId = 999999,
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not found", body.RootElement.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Cancelled")]
    public async Task Create_NotConfirmedBooking_IsRejected(string status)
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory, status: status);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "Nice.",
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

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not finished yet", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Create_BookingOfAnotherUser_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _, bookingId) = await SeedCompletedStayAsync(factory);

        // A different guest tries to review through someone else's booking.
        var (otherGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var response = await otherGuest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_BookingOfAnotherHouse_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var otherHouseId = await CreateHouseAsync(owner, name: "Other House");

        var response = await guest.PostAsJsonAsync($"/api/houses/{otherHouseId}/reviews", new
        {
            bookingId,
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(System.Text.Json.JsonValueKind.Undefined,
            body.RootElement.GetProperty("errors").GetProperty("bookingId").ValueKind);
    }

    [Fact]
    public async Task Create_DuplicateReviewForTheSameBooking_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var first = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "First review.",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = "Second review.",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.Contains("already been reviewed", body.RootElement.GetProperty("message").GetString());
        Assert.Equal(1, await CountReviewsAsync(factory, houseId));
    }

    [Fact]
    public async Task Create_NonExistingHouse_Returns404()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/houses/999999/reviews", new
        {
            bookingId = 1,
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_EmptyComment_IsRejected(string comment)
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_TooLongComment_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, bookingId) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            bookingId,
            comment = new string('x', 2001),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await CountReviewsAsync(factory, houseId));
    }

    [Fact]
    public async Task Create_MissingBookingId_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, guest, _) = await SeedCompletedStayAsync(factory);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
        {
            comment = "Nice.",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
