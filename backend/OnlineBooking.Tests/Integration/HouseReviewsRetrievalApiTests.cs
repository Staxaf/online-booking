using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving house reviews (KAN-72).
/// </summary>
public class HouseReviewsRetrievalApiTests : IntegrationTestBase
{
    public HouseReviewsRetrievalApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    /// <summary>Creates a house and submits reviews for it through the API.</summary>
    private static async Task<(int HouseId, HttpClient GuestA, HttpClient GuestB)> SeedReviewedHouseAsync(
        CustomWebApplicationFactory factory,
        int reviewCount)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Reviewed House");

        HttpClient? firstGuest = null;
        for (var i = 0; i < reviewCount; i++)
        {
            var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
            var bookingId = await BookingSeed.SeedBookingForUserAsync(
                factory, houseId, email, "Confirmed",
                checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-6),
                checkOut: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3));
            var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/reviews", new
            {
                bookingId,
                comment = $"Review number {i + 1}.",
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            if (i == 0)
            {
                firstGuest = guest;
            }
        }

        var guestB = factory.CreateClient();
        return (houseId, firstGuest!, guestB);
    }

    [Fact]
    public async Task GetReviews_ReturnsTheReviewsOfTheHouse_WithAuthorAndDate()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _, _) = await SeedReviewedHouseAsync(factory, reviewCount: 2);

        // No authentication: the review list is public.
        var response = await factory.CreateClient().GetAsync($"/api/houses/{houseId}/reviews");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());

        foreach (var review in items.EnumerateArray())
        {
            Assert.Equal(houseId, review.GetProperty("houseId").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(review.GetProperty("comment").GetString()));
            var author = review.GetProperty("author");
            Assert.True(author.GetProperty("id").GetInt32() > 0);
            Assert.False(string.IsNullOrWhiteSpace(author.GetProperty("name").GetString()));
            Assert.True(review.GetProperty("createdAt").GetDateTime() <= DateTime.UtcNow);
        }
    }

    [Fact]
    public async Task GetReviews_NewestFirst_AndPaginated()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _, _) = await SeedReviewedHouseAsync(factory, reviewCount: 3);

        var response = await factory.CreateClient().GetAsync(
            $"/api/houses/{houseId}/reviews?page=1&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(3, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
        Assert.True(body.RootElement.GetProperty("hasNext").GetBoolean());
    }

    [Fact]
    public async Task GetReviews_HouseWithoutReviews_ReturnsEmptyList()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Unreviewed House");

        var response = await factory.CreateClient().GetAsync($"/api/houses/{houseId}/reviews");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task GetReviews_NonExistingHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/reviews");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetReviews_InvalidHouseIdentifier_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/not-a-number/reviews");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
