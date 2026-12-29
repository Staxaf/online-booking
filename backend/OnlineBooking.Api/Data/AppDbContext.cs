using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Data;

/// <summary>
/// Entity Framework Core database context for the SQLite database of the platform.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    /// <summary>Accounts: guests and house owners.</summary>
    public DbSet<AppUser> Users => Set<AppUser>();

    /// <summary>Houses offered for booking.</summary>
    public DbSet<House> Houses => Set<House>();

    /// <summary>Special prices overriding the base price on specific dates.</summary>
    public DbSet<SpecialPrice> SpecialPrices => Set<SpecialPrice>();

    /// <summary>Photos uploaded for houses.</summary>
    public DbSet<HouseImage> HouseImages => Set<HouseImage>();

    /// <summary>Bookings of houses by users.</summary>
    public DbSet<Booking> Bookings => Set<Booking>();

    /// <summary>Written reviews of houses left by guests after completed stays.</summary>
    public DbSet<HouseReview> HouseReviews => Set<HouseReview>();

    /// <summary>Numerical ratings of houses left by guests after completed stays.</summary>
    public DbSet<HouseRating> HouseRatings => Set<HouseRating>();

    /// <summary>Houses saved by users as favorites.</summary>
    public DbSet<FavoriteHouse> FavoriteHouses => Set<FavoriteHouse>();

    /// <summary>Promo codes managed by administrators and applied to bookings by guests.</summary>
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();

    /// <summary>Usage records linking promo codes to the bookings and users that applied them.</summary>
    public DbSet<PromoCodeUsage> PromoCodeUsages => Set<PromoCodeUsage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users", table =>
            {
                // The database itself only accepts known role values.
                table.HasCheckConstraint("CK_Users_Role", "Role IN ('Guest', 'Owner', 'Admin')");
            });

            entity.Property(user => user.Name).IsRequired().HasMaxLength(100);
            entity.Property(user => user.Email).IsRequired().HasMaxLength(254);
            entity.Property(user => user.PasswordHash).IsRequired();
            entity.Property(user => user.Role).IsRequired().HasMaxLength(20);
            entity.Property(user => user.CreatedAt);

            // E-mail addresses identify accounts and must be unique.
            entity.HasIndex(user => user.Email).IsUnique().HasDatabaseName("IX_Users_Email");
        });

        modelBuilder.Entity<House>(entity =>
        {
            entity.Property(house => house.Name).IsRequired().HasMaxLength(100);
            entity.Property(house => house.Description).IsRequired().HasMaxLength(2000);
            entity.Property(house => house.Location).IsRequired().HasMaxLength(200);
            entity.Property(house => house.Capacity);
            entity.Property(house => house.BasePrice).HasPrecision(18, 2);
            entity.Property(house => house.Currency).IsRequired().HasMaxLength(3);
            entity.Property(house => house.CreatedAt);
            entity.Property(house => house.UpdatedAt);

            // A house belongs to its owner; deleting the account removes its houses.
            entity.HasOne(house => house.Owner)
                .WithMany()
                .HasForeignKey(house => house.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SpecialPrice>(entity =>
        {
            entity.Property(specialPrice => specialPrice.StartDate);
            entity.Property(specialPrice => specialPrice.EndDate);
            entity.Property(specialPrice => specialPrice.Price).HasPrecision(18, 2);
            entity.Property(specialPrice => specialPrice.CreatedAt);
            entity.Property(specialPrice => specialPrice.UpdatedAt);

            // Special prices are removed together with their house.
            entity.HasOne(specialPrice => specialPrice.House)
                .WithMany()
                .HasForeignKey(specialPrice => specialPrice.HouseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(specialPrice => new { specialPrice.HouseId, specialPrice.StartDate, specialPrice.EndDate })
                .HasDatabaseName("IX_SpecialPrices_House_Range");
        });

        modelBuilder.Entity<HouseImage>(entity =>
        {
            entity.Property(image => image.FileName).IsRequired().HasMaxLength(255);
            entity.Property(image => image.StoredName).IsRequired().HasMaxLength(255);
            entity.Property(image => image.Url).IsRequired().HasMaxLength(512);
            entity.Property(image => image.IsPrimary);
            entity.Property(image => image.CreatedAt);

            // Images are removed together with their house.
            entity.HasOne(image => image.House)
                .WithMany()
                .HasForeignKey(image => image.HouseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(image => new { image.HouseId, image.IsPrimary })
                .HasDatabaseName("IX_HouseImages_House_Primary");
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("Bookings", table =>
            {
                // The database itself only accepts known status values.
                table.HasCheckConstraint("CK_Bookings_Status", "Status IN ('Pending', 'Confirmed', 'Cancelled')");
                // The cancelling party is either the house owner or the booking guest.
                table.HasCheckConstraint("CK_Bookings_CancelledBy", "CancelledBy IS NULL OR CancelledBy IN ('Owner', 'Guest')");
            });

            entity.Property(booking => booking.Status).IsRequired().HasMaxLength(20);
            entity.Property(booking => booking.CheckIn);
            entity.Property(booking => booking.CheckOut);
            entity.Property(booking => booking.Guests);
            entity.Property(booking => booking.BaseTotalPrice).HasPrecision(18, 2);
            entity.Property(booking => booking.DiscountAmount).HasPrecision(18, 2);
            entity.Property(booking => booking.TotalPrice).HasPrecision(18, 2);
            entity.Property(booking => booking.PromoCode).HasMaxLength(50);
            entity.Property(booking => booking.PromoCodeId);

            // A booking keeps the promo code it was created with; deleting a code that is
            // referenced by bookings is rejected by the management API (and by the database).
            entity.HasOne(booking => booking.PromoCodeRef)
                .WithMany()
                .HasForeignKey(booking => booking.PromoCodeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(booking => booking.Currency).IsRequired().HasMaxLength(3);
            entity.Property(booking => booking.CreatedAt);
            entity.Property(booking => booking.UpdatedAt);

            // Bookings are removed together with their house; the house deletion guard
            // prevents deleting a house while it has active bookings.
            entity.HasOne(booking => booking.House)
                .WithMany()
                .HasForeignKey(booking => booking.HouseId)
                .OnDelete(DeleteBehavior.Cascade);

            // A booking always belongs to the user who created it.
            entity.HasOne(booking => booking.User)
                .WithMany()
                .HasForeignKey(booking => booking.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Availability checks look up the bookings of one house by period.
            entity.HasIndex(booking => new { booking.HouseId, booking.CheckIn, booking.CheckOut })
                .HasDatabaseName("IX_Bookings_House_Period");
        });

        modelBuilder.Entity<HouseReview>(entity =>
        {
            entity.Property(review => review.Comment).IsRequired().HasMaxLength(2000);
            entity.Property(review => review.CreatedAt);

            // Reviews are removed together with their house and their booking; the author
            // account is never deleted through a review.
            entity.HasOne(review => review.House)
                .WithMany()
                .HasForeignKey(review => review.HouseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(review => review.Booking)
                .WithMany()
                .HasForeignKey(review => review.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(review => review.User)
                .WithMany()
                .HasForeignKey(review => review.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // One review per booking: duplicates are prevented by the database itself.
            entity.HasIndex(review => review.BookingId).IsUnique().HasDatabaseName("IX_HouseReviews_Booking");
        });

        modelBuilder.Entity<HouseRating>(entity =>
        {
            entity.Property(rating => rating.Value);
            entity.Property(rating => rating.CreatedAt);

            // Ratings are removed together with their house and their booking; the author
            // account is never deleted through a rating.
            entity.HasOne(rating => rating.House)
                .WithMany()
                .HasForeignKey(rating => rating.HouseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rating => rating.Booking)
                .WithMany()
                .HasForeignKey(rating => rating.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rating => rating.User)
                .WithMany()
                .HasForeignKey(rating => rating.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // One rating per booking: duplicates are prevented by the database itself.
            entity.HasIndex(rating => rating.BookingId).IsUnique().HasDatabaseName("IX_HouseRatings_Booking");
        });

        modelBuilder.Entity<FavoriteHouse>(entity =>
        {
            entity.Property(favorite => favorite.CreatedAt);

            // Favorites are removed together with their house; user accounts are never
            // deleted through a favorite.
            entity.HasOne(favorite => favorite.House)
                .WithMany()
                .HasForeignKey(favorite => favorite.HouseId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(favorite => favorite.User)
                .WithMany()
                .HasForeignKey(favorite => favorite.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // A user can save each house once: duplicates are prevented by the database itself.
            entity.HasIndex(favorite => new { favorite.UserId, favorite.HouseId })
                .IsUnique()
                .HasDatabaseName("IX_FavoriteHouses_User_House");
        });

        modelBuilder.Entity<PromoCode>(entity =>
        {
            entity.ToTable("PromoCodes", table =>
            {
                // The database itself only accepts known discount types.
                table.HasCheckConstraint("CK_PromoCodes_DiscountType", "DiscountType IN ('Fixed', 'Percentage')");
            });

            entity.Property(promoCode => promoCode.Code).IsRequired().HasMaxLength(50);
            entity.Property(promoCode => promoCode.DiscountType).IsRequired().HasMaxLength(20);
            entity.Property(promoCode => promoCode.DiscountValue).HasPrecision(18, 2);
            entity.Property(promoCode => promoCode.ValidFrom);
            entity.Property(promoCode => promoCode.ValidTo);
            entity.Property(promoCode => promoCode.MaxUsageCount);
            entity.Property(promoCode => promoCode.MaxUsagePerUser);
            entity.Property(promoCode => promoCode.IsActive);
            entity.Property(promoCode => promoCode.CreatedAt);
            entity.Property(promoCode => promoCode.UpdatedAt);

            // Code strings identify promo codes and must be unique.
            entity.HasIndex(promoCode => promoCode.Code).IsUnique().HasDatabaseName("IX_PromoCodes_Code");
        });

        modelBuilder.Entity<PromoCodeUsage>(entity =>
        {
            entity.Property(usage => usage.ReservedAt);
            entity.Property(usage => usage.ReleasedAt);

            // Usage records follow their promo code and their booking; the user account is
            // never deleted through a usage record.
            entity.HasOne(usage => usage.PromoCode)
                .WithMany()
                .HasForeignKey(usage => usage.PromoCodeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(usage => usage.Booking)
                .WithMany()
                .HasForeignKey(usage => usage.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(usage => usage.User)
                .WithMany()
                .HasForeignKey(usage => usage.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // One usage record per booking: reservations are unique by construction.
            entity.HasIndex(usage => usage.BookingId).IsUnique().HasDatabaseName("IX_PromoCodeUsages_Booking");

            // Limit checks count the unreleased usages of one code.
            entity.HasIndex(usage => new { usage.PromoCodeId, usage.ReleasedAt })
                .HasDatabaseName("IX_PromoCodeUsages_Code_Released");
        });
    }
}
