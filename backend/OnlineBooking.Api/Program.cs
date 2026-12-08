using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Turn model-state validation errors of [ApiController] controllers into a single
// consistent error body: { message, errors: { field: [ messages ] } }.
builder.Services.Configure<Microsoft.AspNetCore.Mvc.ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .Select(entry => new
            {
                Field = NormalizeFieldKey(entry.Key),
                Messages = entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? error.Exception?.Message ?? "Invalid value."
                        : error.ErrorMessage)
                    .Where(message => !string.IsNullOrWhiteSpace(message))
                    .ToArray(),
            })
            .Where(entry => entry.Messages.Length > 0)
            .GroupBy(entry => entry.Field, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.SelectMany(entry => entry.Messages).ToArray(), StringComparer.OrdinalIgnoreCase);

        var body = new OnlineBooking.Api.Contracts.ErrorResponse("Validation failed", errors);
        return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(body);
    };
});

// Swagger / OpenAPI documentation (available at /swagger).
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Online Booking API",
        Version = "v1",
        Description = "REST API for the online house booking platform: accounts, houses, pricing and images.",
    });
});

var app = builder.Build();

/// <summary>Removes the JSON-path prefix (e.g. "$.email" -> "email") and camel-cases the field name.</summary>
static string NormalizeFieldKey(string key)
{
    var field = key.StartsWith("$.") ? key[2..] : key;
    field = field.Replace("$", string.Empty);
    if (field.Length == 0)
    {
        return "request";
    }

    return JsonNamingPolicy.CamelCase.ConvertName(field);
}

// Serve the Swagger UI in every environment of this project so that
// the API can always be explored during development.
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Online Booking API v1");
});

app.MapControllers();

// Simple health check endpoint.
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>
/// Marker class that allows the test project to use <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program { }
