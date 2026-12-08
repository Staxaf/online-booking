namespace OnlineBooking.Api.Services;

/// <summary>
/// Stores and removes house image files. Files of a house live in their own subdirectory
/// and are served publicly under the /uploads request path.
/// </summary>
public interface IImageStorage
{
    /// <summary>
    /// Stores the file content for the given house and returns the public URL of the image.
    /// </summary>
    Task<string> SaveAsync(int houseId, string storedName, Stream content);

    /// <summary>Removes the stored file of a house image.</summary>
    void Delete(int houseId, string storedName);

    /// <summary>Physical root directory of the uploads storage (used for serving files).</summary>
    string RootDirectory { get; }
}
