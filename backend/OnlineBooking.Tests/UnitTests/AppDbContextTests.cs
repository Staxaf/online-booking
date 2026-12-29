using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Tests for the users storage (KAN-25): role information is stored, e-mail addresses
/// are unique and the database only accepts known role values.
/// </summary>
public class AppDbContextTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;

    public AppDbContextTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
    }

    [Fact]
    public void User_Is_Stored_With_Its_Role()
    {
        _db.Users.Add(new AppUser
        {
            Name = "Illia Kostiuk",
            Email = "illia@example.com",
            PasswordHash = "hash",
            Role = Roles.Owner,
            CreatedAt = DateTime.UtcNow,
        });
        _db.SaveChanges();

        var stored = _db.Users.Single(user => user.Email == "illia@example.com");
        Assert.Equal(Roles.Owner, stored.Role);
        Assert.Equal("Illia Kostiuk", stored.Name);
    }

    [Fact]
    public void Default_Role_Of_A_New_User_Is_Guest()
    {
        var user = new AppUser { Name = "Guest", Email = "guest@example.com", PasswordHash = "hash" };
        Assert.Equal(Roles.Guest, user.Role);
    }

    [Fact]
    public void Duplicate_Email_Is_Rejected()
    {
        // The API stores e-mail addresses lower-cased, so the database-level unique
        // index is the last line of defense for exact duplicates.
        _db.Users.Add(new AppUser { Name = "A", Email = "dup@example.com", PasswordHash = "hash", Role = Roles.Guest });
        _db.SaveChanges();

        _db.Users.Add(new AppUser { Name = "B", Email = "dup@example.com", PasswordHash = "hash", Role = Roles.Owner });
        Assert.Throws<DbUpdateException>(() => _db.SaveChanges());
    }

    [Fact]
    public void Database_Check_Constraint_Rejects_Unknown_Role()
    {
        _db.Users.Add(new AppUser { Name = "C", Email = "c@example.com", PasswordHash = "hash", Role = "Superowner" });
        Assert.Throws<DbUpdateException>(() => _db.SaveChanges());
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
