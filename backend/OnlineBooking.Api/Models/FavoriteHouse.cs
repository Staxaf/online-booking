namespace OnlineBooking.Api.Models;

/// <summary>
/// A house saved by a user as a favorite. Each user can save each house once.
/// </summary>
public class FavoriteHouse
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>The user who saved the house.</summary>
    public int UserId { get; set; }

    /// <summary>Navigation to the user who saved the house.</summary>
    public AppUser User { get; set; } = null!;

    /// <summary>The saved house.</summary>
    public int HouseId { get; set; }

    /// <summary>Navigation to the saved house.</summary>
    public House House { get; set; } = null!;

    /// <summary>UTC moment the house was saved.</summary>
    public DateTime CreatedAt { get; set; }
}
