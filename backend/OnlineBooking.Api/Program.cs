using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Services;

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

    // Allow calling protected endpoints from the Swagger UI with a JWT.
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT authorization header. Obtain a token via /api/auth/login and pass it as \"Bearer {token}\".",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
    });
    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer",
                },
            },
            Array.Empty<string>()
        },
    });

    // Include the XML documentation of the controllers and contracts in the Swagger UI.
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
    }
});

// Application services.
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IHouseDeletionGuard, HouseDeletionGuard>();
builder.Services.AddScoped<IPricingService, PricingService>();
builder.Services.AddScoped<ICostCalculator, CostCalculator>();
builder.Services.AddScoped<IAvailabilityValidator, AvailabilityValidator>();
builder.Services.AddScoped<IBookingStatusService, BookingStatusService>();
builder.Services.AddScoped<IBookingCancellationService, BookingCancellationService>();
builder.Services.AddScoped<IPromoCodeValidator, PromoCodeValidator>();
builder.Services.AddScoped<IPromoDiscountCalculator, PromoDiscountCalculator>();
builder.Services.AddSingleton<IImageStorage, FileSystemImageStorage>();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<UploadsOptions>(builder.Configuration.GetSection(UploadsOptions.SectionName));

// Database: SQLite via EF Core. The default file lives next to the API content root in /data.
var databasePath = Path.Combine(builder.Environment.ContentRootPath, "data", "onlinebooking.db");
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    connectionString = $"Data Source={databasePath}";
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

// JWT authentication for protected endpoints.
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });

// Role-based access control: policies for the two platform roles.
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.OwnerOnly, policy => policy.RequireRole(Roles.Owner));
    options.AddPolicy(Policies.GuestOnly, policy => policy.RequireRole(Roles.Guest));
    options.AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.Admin));
});

var app = builder.Build();

// Apply EF Core migrations to the SQLite database on startup (except in the Testing
// environment, where the test factory prepares an in-memory database itself) and seed
// demo data when the database is still empty.
if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
        await DbSeeder.SeedAsync(
            db,
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
            app.Services.GetRequiredService<IImageStorage>());
    }
}

// Removes the JSON-path prefix (e.g. "$.email" -> "email") and camel-cases the field name.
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

app.UseAuthentication();
app.UseAuthorization();

// Serve uploaded house images under /uploads.
var imageStorage = app.Services.GetRequiredService<IImageStorage>();
Directory.CreateDirectory(imageStorage.RootDirectory);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(imageStorage.RootDirectory),
    RequestPath = FileSystemImageStorage.PublicRequestPath,
});

app.MapControllers();

// Simple health check endpoint.
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>
/// Marker class that allows the test project to use <c>WebApplicationFactory&lt;Program&gt;</c>.
/// </summary>
public partial class Program { }
