using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the promo code model and the admin management endpoints (KAN-95).
/// </summary>
public class PromoCodeManagementApiTests : IntegrationTestBase
{
    public PromoCodeManagementApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static object ValidPayload(string code = "SUMMER10") => new
    {
        code,
        discountType = "Percentage",
        discountValue = 10m,
        validFrom = "2027-06-01",
        validTo = "2027-08-31",
        maxUsageCount = 500,
        maxUsagePerUser = 1,
    };

    [Fact]
    public async Task Create_WithValidDefinition_Returns201AndStoresIt()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        var response = await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload("summer10"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("SUMMER10", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("Percentage", body.RootElement.GetProperty("discountType").GetString());
        Assert.Equal(10m, body.RootElement.GetProperty("discountValue").GetDecimal());
        Assert.Equal("2027-06-01", body.RootElement.GetProperty("validFrom").GetString());
        Assert.Equal("2027-08-31", body.RootElement.GetProperty("validTo").GetString());
        Assert.Equal(500, body.RootElement.GetProperty("maxUsageCount").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("maxUsagePerUser").GetInt32());
        Assert.True(body.RootElement.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Create_FixedDiscount_StoresTheAmount()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        var response = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "FLAT20",
            discountType = "Fixed",
            discountValue = 20m,
            validFrom = "2027-06-01",
            validTo = "2027-08-31",
            maxUsageCount = 100,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Fixed", body.RootElement.GetProperty("discountType").GetString());
        Assert.Equal(20m, body.RootElement.GetProperty("discountValue").GetDecimal());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("maxUsagePerUser").ValueKind);
    }

    [Fact]
    public async Task Create_DuplicateCode_Returns409()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload());
        // The stored code is upper-cased, so the check catches other cases too.
        var response = await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload("Summer10"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("already exists", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Create_PercentageAbove100_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        var response = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "TOOBIG",
            discountType = "Percentage",
            discountValue = 150m,
            validFrom = "2027-06-01",
            validTo = "2027-08-31",
            maxUsageCount = 100,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined,
            body.RootElement.GetProperty("errors").GetProperty("discountValue").ValueKind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Create_NonPositiveDiscountValue_Returns400(decimal value)
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        var response = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "BADVALUE",
            discountType = "Fixed",
            discountValue = value,
            validFrom = "2027-06-01",
            validTo = "2027-08-31",
            maxUsageCount = 100,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_UnorderedValidityPeriod_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        var response = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "BACKWARDS",
            discountType = "Fixed",
            discountValue = 10m,
            validFrom = "2027-08-31",
            validTo = "2027-06-01",
            maxUsageCount = 100,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined,
            body.RootElement.GetProperty("errors").GetProperty("validFrom").ValueKind);
    }

    [Fact]
    public async Task Create_UnknownDiscountType_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);

        var response = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "MYSTERY",
            discountType = "Teleportation",
            discountValue = 10m,
            validFrom = "2027-06-01",
            validTo = "2027-08-31",
            maxUsageCount = 100,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Guest")]
    [InlineData("Owner")]
    public async Task Create_NonAdministrator_Returns403(string role)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = await CreateAuthenticatedClientAsync(factory, role);

        var response = await client.PostAsJsonAsync("/api/promo-codes", ValidPayload());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/promo-codes", ValidPayload());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Registration_CannotCreateAdministratorAccounts()
    {
        using var factory = new CustomWebApplicationFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Sneaky Admin",
            email = $"sneaky-{Guid.NewGuid():N}@example.com",
            password = "Password123!",
            role = "Admin",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_ReturnsTheStoredCodes_PagedAndNewestFirst()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload("FIRSTCODE"));
        await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload("SECONDCODE"));

        var response = await admin.GetAsync("/api/promo-codes?page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
        // Newest first: the second created code leads the list.
        Assert.Equal("SECONDCODE", body.RootElement.GetProperty("items")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Update_ReplacesTheDefinition()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        var created = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload()));
        var id = created.RootElement.GetProperty("id").GetInt32();

        var response = await admin.PutAsJsonAsync($"/api/promo-codes/{id}", new
        {
            code = "SUMMER15",
            discountType = "Percentage",
            discountValue = 15m,
            validFrom = "2027-06-01",
            validTo = "2027-09-30",
            maxUsageCount = 200,
            maxUsagePerUser = 2,
            isActive = true,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("SUMMER15", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(15m, body.RootElement.GetProperty("discountValue").GetDecimal());
        Assert.Equal(200, body.RootElement.GetProperty("maxUsageCount").GetInt32());
    }

    [Fact]
    public async Task Update_ToAnExistingCode_Returns409()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload("TAKENCODE"));
        var created = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload("OTHERCODE")));
        var id = created.RootElement.GetProperty("id").GetInt32();

        var response = await admin.PutAsJsonAsync($"/api/promo-codes/{id}", new
        {
            code = "TAKENCODE",
            discountType = "Percentage",
            discountValue = 15m,
            validFrom = "2027-06-01",
            validTo = "2027-08-31",
            maxUsageCount = 200,
            isActive = true,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Deactivate_KeepsTheCodeStoredButInactive()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        var created = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload()));
        var id = created.RootElement.GetProperty("id").GetInt32();

        var response = await admin.PostAsync($"/api/promo-codes/{id}/deactivate", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.False(body.RootElement.GetProperty("isActive").GetBoolean());

        // The code stays in the list after deactivation.
        var list = await ReadJsonAsync(await admin.GetAsync("/api/promo-codes"));
        Assert.Equal(1, list.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Delete_UnreferencedCode_Returns204()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        var created = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/promo-codes", ValidPayload()));
        var id = created.RootElement.GetProperty("id").GetInt32();

        var response = await admin.DeleteAsync($"/api/promo-codes/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var list = await ReadJsonAsync(await admin.GetAsync("/api/promo-codes"));
        Assert.Equal(0, list.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Delete_ReferencedByABooking_Returns409AndStaysStored()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        // A code whose validity window covers today, so a booking can be created with it.
        var created = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "SUMMER10",
            discountType = "Percentage",
            discountValue = 10m,
            validFrom = "2026-01-01",
            validTo = "2030-12-31",
            maxUsageCount = 500,
            maxUsagePerUser = 1,
        }));
        var id = created.RootElement.GetProperty("id").GetInt32();

        // A booking that was created with the code references it by its string.
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var booking = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-07-10",
            checkOut = "2027-07-14",
            promoCode = "SUMMER10",
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        var response = await admin.DeleteAsync($"/api/promo-codes/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("deactivate", body.RootElement.GetProperty("message").GetString());

        var list = await ReadJsonAsync(await admin.GetAsync("/api/promo-codes"));
        Assert.Equal(1, list.RootElement.GetProperty("totalItems").GetInt32());
    }
}
