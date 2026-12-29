using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;

namespace OnlineBooking.Api.Data;

/// <summary>
/// Seeds demo data into an empty database on startup: a demo owner and a demo guest
/// (see the README for the credentials), several houses with base prices, special-date
/// rates and photo galleries. Databases that already contain accounts are left
/// untouched, so user data is never overwritten.
/// </summary>
public static class DbSeeder
{
    private const string DemoPassword = "Password123!";

    public static async Task SeedAsync(AppDbContext db, IPasswordHasher passwordHasher, IImageStorage storage)
    {
        if (await db.Users.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;
        var passwordHash = passwordHasher.Hash(DemoPassword);

        var owner = new AppUser
        {
            Name = "Illia Kostiuk",
            Email = "owner@demo.com",
            PasswordHash = passwordHash,
            Role = Roles.Owner,
            CreatedAt = now,
        };

        var guest = new AppUser
        {
            Name = "Guest Demo",
            Email = "guest@demo.com",
            PasswordHash = passwordHash,
            Role = Roles.Guest,
            CreatedAt = now,
        };

        // Administrator accounts are provisioned, never registered; the demo database
        // carries one so the promo code management API can be tried out.
        var admin = new AppUser
        {
            Name = "Admin Demo",
            Email = "admin@demo.com",
            PasswordHash = passwordHash,
            Role = Roles.Admin,
            CreatedAt = now,
        };

        db.Users.AddRange(owner, guest, admin);
        // Save the accounts first so that the demo owner receives its database id
        // before the houses reference it.
        await db.SaveChangesAsync();

        var houses = new[]
        {
            new House
            {
                OwnerId = owner.Id,
                Name = "Sunny Lakeside Cabin",
                Description = "A cozy wooden cabin right at the lake shore with a fireplace, sauna and a large terrace for morning coffee. Swimming and kayaking in the summer, ice fishing in the winter.",
                Location = "Lake View Road 12, Carpathians",
                Capacity = 4,
                BasePrice = 95.50m,
                Currency = "USD",
                CreatedAt = now.AddDays(-21),
                UpdatedAt = now.AddDays(-21),
            },
            new House
            {
                OwnerId = owner.Id,
                Name = "Pine Forest House",
                Description = "A quiet house deep in the pine forest: floor-to-ceiling windows, a wood stove and hiking trails starting at the doorstep. Ideal for a digital detox weekend.",
                Location = "Forest Lane 7, Bukovel",
                Capacity = 6,
                BasePrice = 120.00m,
                Currency = "USD",
                CreatedAt = now.AddDays(-16),
                UpdatedAt = now.AddDays(-16),
            },
            new House
            {
                OwnerId = owner.Id,
                Name = "Sunset View Loft",
                Description = "A bright city loft with panoramic sunset views over the river. Two bedrooms, a fully equipped kitchen and a co-working corner with fast Wi-Fi.",
                Location = "Harbor Street 45, Kyiv",
                Capacity = 2,
                BasePrice = 70.00m,
                Currency = "USD",
                CreatedAt = now.AddDays(-9),
                UpdatedAt = now.AddDays(-9),
            },
            new House
            {
                OwnerId = owner.Id,
                Name = "Mountain Chalet",
                Description = "A stone-and-wood chalet at 900 m altitude with a ski-in ski-out location in winter and alpine meadows in summer. Sleeps up to eight guests.",
                Location = "Alpine Way 3, Vorokhta",
                Capacity = 8,
                BasePrice = 210.00m,
                Currency = "EUR",
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now.AddDays(-5),
            },
        };

        db.Houses.AddRange(houses);
        await db.SaveChangesAsync();

        await SeedSpecialPricesAsync(db, houses, now);
        await SeedImagesAsync(db, houses, storage, now);
        await SeedPromoCodesAsync(db, now);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Adds a demo promo code so the booking flow can show a discount on a fresh database.
    /// </summary>
    private static async Task SeedPromoCodesAsync(AppDbContext db, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);

        db.PromoCodes.Add(new PromoCode
        {
            Code = "WELCOME10",
            DiscountType = PromoDiscountType.Percentage,
            DiscountValue = 10m,
            ValidFrom = today.AddDays(-7),
            ValidTo = today.AddDays(180),
            MaxUsageCount = 1000,
            MaxUsagePerUser = 1,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        });

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Adds realistic special-date rates around the upcoming weeks. Ranges of a single
    /// house never overlap (the API enforces this rule for user input as well).
    /// </summary>
    private static async Task SeedSpecialPricesAsync(AppDbContext db, House[] houses, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);

        var specialPrices = new List<SpecialPrice>
        {
            // Weekend rate for the cabin: Friday to Sunday in two weeks.
            New(houses[0].Id, today.AddDays(12), today.AddDays(14), 125.00m, now),
            // Christmas holidays at the lakeside cabin are almost booked out.
            New(houses[0].Id, today.AddDays(40), today.AddDays(47), 165.00m, now),

            // High-season week in the pine forest house.
            New(houses[1].Id, today.AddDays(20), today.AddDays(27), 150.00m, now),

            // City loft gets cheaper during the off-season week.
            New(houses[2].Id, today.AddDays(5), today.AddDays(11), 55.00m, now),

            // Ski opening week at the chalet.
            New(houses[3].Id, today.AddDays(35), today.AddDays(42), 260.00m, now),
        };

        db.SpecialPrices.AddRange(specialPrices);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Copies the bundled seed photos into the image storage of each house and records
    /// them as house images; the first photo of every house becomes its cover image.
    /// </summary>
    private static async Task SeedImagesAsync(AppDbContext db, House[] houses, IImageStorage storage, DateTime now)
    {
        var assetsDirectory = Path.Combine(AppContext.BaseDirectory, "Data", "SeedAssets");
        var photoPlan = new Dictionary<int, string[]>
        {
            [houses[0].Id] = ["seed-lake.png", "seed-sunset.png", "seed-forest.png"],
            [houses[1].Id] = ["seed-forest.png", "seed-mountain.png"],
            [houses[2].Id] = ["seed-city.png"],
            [houses[3].Id] = ["seed-mountain.png", "seed-warm.png", "seed-sunset.png", "seed-lake.png"],
        };

        foreach (var (houseId, fileNames) in photoPlan)
        {
            for (var index = 0; index < fileNames.Length; index++)
            {
                var fileName = fileNames[index];
                var assetPath = Path.Combine(assetsDirectory, fileName);
                if (!File.Exists(assetPath))
                {
                    continue;
                }

                var storedName = $"seed-{index + 1}-{fileName}";
                string url;
                await using (var content = File.OpenRead(assetPath))
                {
                    url = await storage.SaveAsync(houseId, storedName, content);
                }

                db.HouseImages.Add(new HouseImage
                {
                    HouseId = houseId,
                    FileName = fileName,
                    StoredName = storedName,
                    Url = url,
                    IsPrimary = index == 0,
                    CreatedAt = now.AddMinutes(index),
                });
            }
        }
    }

    private static SpecialPrice New(int houseId, DateOnly from, DateOnly to, decimal price, DateTime now) =>
        new()
        {
            HouseId = houseId,
            StartDate = from,
            EndDate = to,
            Price = price,
            CreatedAt = now,
            UpdatedAt = now,
        };
}
