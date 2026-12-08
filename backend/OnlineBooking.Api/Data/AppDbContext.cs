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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users", table =>
            {
                // The database itself only accepts known role values.
                table.HasCheckConstraint("CK_Users_Role", "Role IN ('Guest', 'Owner')");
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
    }
}
