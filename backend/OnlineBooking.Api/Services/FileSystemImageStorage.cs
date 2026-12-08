using Microsoft.Extensions.Options;

namespace OnlineBooking.Api.Services;

/// <summary>
/// File-system implementation of <see cref="IImageStorage"/>. Images of a house are stored
/// under <c>{root}/house-{houseId}/</c> and served under <c>/uploads/house-{id}/...</c>.
/// </summary>
public sealed class FileSystemImageStorage : IImageStorage
{
    public const string PublicRequestPath = "/uploads";

    private readonly string _root;

    public FileSystemImageStorage(IWebHostEnvironment environment, IOptions<UploadsOptions> options)
    {
        // Tests get their own temporary storage so that test artifacts never touch the repo.
        _root = environment.IsEnvironment("Testing")
            ? Path.Combine(Path.GetTempPath(), $"online-booking-uploads-{Guid.NewGuid():N}")
            : Path.Combine(environment.ContentRootPath, options.Value.Path);
    }

    /// <inheritdoc />
    public string RootDirectory => _root;

    /// <inheritdoc />
    public async Task<string> SaveAsync(int houseId, string storedName, Stream content)
    {
        var houseDirectory = Path.Combine(_root, HouseDirectory(houseId));
        Directory.CreateDirectory(houseDirectory);

        var physicalPath = Path.Combine(houseDirectory, storedName);
        await using var target = File.Create(physicalPath);
        await content.CopyToAsync(target);

        return $"{PublicRequestPath}/{HouseDirectory(houseId)}/{storedName}";
    }

    /// <inheritdoc />
    public void Delete(int houseId, string storedName)
    {
        var physicalPath = Path.Combine(_root, HouseDirectory(houseId), storedName);
        if (File.Exists(physicalPath))
        {
            File.Delete(physicalPath);
        }
    }

    private static string HouseDirectory(int houseId) => $"house-{houseId}";
}
