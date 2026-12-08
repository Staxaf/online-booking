var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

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
