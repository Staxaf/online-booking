using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Models;

/// <summary>
/// A photo of a house stored by the upload API and linked to the house.
/// </summary>
public class HouseImage
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>House the image belongs to.</summary>
    public int HouseId { get; set; }

    /// <summary>Navigation to the house.</summary>
    public House House { get; set; } = null!;

    /// <summary>Original file name as uploaded by the owner.</summary>
    [Required, StringLength(255)]
    public string FileName { get; set; } = string.Empty;

    /// <summary>Name of the stored file inside the house storage directory.</summary>
    [Required, StringLength(255)]
    public string StoredName { get; set; } = string.Empty;

    /// <summary>Public URL of the image (/uploads/house-{id}/{storedName}).</summary>
    [Required, StringLength(512)]
    public string Url { get; set; } = string.Empty;

    /// <summary>Whether this image is the primary (cover) image of the house; one per house.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>UTC moment the image was uploaded.</summary>
    public DateTime CreatedAt { get; set; }
}
