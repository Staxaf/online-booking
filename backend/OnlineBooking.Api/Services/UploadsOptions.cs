namespace OnlineBooking.Api.Services;

/// <summary>Upload storage settings bound from the "Api:Uploads" configuration section.</summary>
public sealed class UploadsOptions
{
    public const string SectionName = "Api:Uploads";

    /// <summary>Directory where uploaded images are stored (relative to the content root).</summary>
    public string Path { get; set; } = "uploads";

    /// <summary>Maximum accepted file size, in bytes (default 5 MB).</summary>
    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Allowed image file extensions (with the leading dot).</summary>
    public string[] AllowedExtensions { get; set; } = { ".jpg", ".jpeg", ".png", ".webp" };
}
