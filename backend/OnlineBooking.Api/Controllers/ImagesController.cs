using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;

namespace OnlineBooking.Api.Controllers;

/// <summary>
/// Owner operations on the images of a house: upload, list, delete and primary selection.
/// Retrieving the images is public, everything else requires the owner of the house.
/// </summary>
[ApiController]
[Route("api/houses/{houseId:int}/images")]
[Produces("application/json")]
public class ImagesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IImageStorage _storage;
    private readonly UploadsOptions _uploadsOptions;

    public ImagesController(AppDbContext db, IImageStorage storage, IOptions<UploadsOptions> uploadsOptions)
    {
        _db = db;
        _storage = storage;
        _uploadsOptions = uploadsOptions.Value;
    }

    /// <summary>
    /// Returns all images of a house ordered by the defined order: the primary image first,
    /// then by upload order. Public information — house photos are visible to everyone.
    /// Houses without images return an empty list.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <returns>The ordered list of images with identifiers, URLs and primary flags.</returns>
    /// <response code="200">The images of the house (empty when none exist).</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<HouseImageResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<HouseImageResponse>>> List(int houseId)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var images = await _db.HouseImages
            .Where(image => image.HouseId == houseId)
            .OrderByDescending(image => image.IsPrimary)
            .ThenBy(image => image.CreatedAt)
            .ThenBy(image => image.Id)
            .ToListAsync();

        return Ok(images.Select(ToResponse).ToList());
    }

    /// <summary>
    /// Uploads an image for a house (multipart/form-data, form field "file"). Only the owner
    /// of the house may upload; the file must be a supported image type within the size limit.
    /// The first image of a house automatically becomes its primary (cover) image.
    /// The file is bound through a form model because Swashbuckle cannot describe a bare
    /// [FromForm] IFormFile parameter in OpenAPI. Degenerate multipart bodies (empty or
    /// unreadable forms) do not fail validation: the action answers them itself with
    /// "No file was uploaded." (see TolerateUnreadableFormAttribute).
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="form">The upload form containing the image file (null when the form is degenerate).</param>
    /// <returns>The created image record with its URL.</returns>
    /// <response code="201">The image was stored and linked to the house.</response>
    /// <response code="400">No file was uploaded, or its type/size is not accepted.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house with the given id exists.</response>
    [HttpPost]
    [Authorize(Policy = Policies.OwnerOnly)]
    [Consumes("multipart/form-data")]
    [TolerateUnreadableForm(Order = -3000)]
    [ProducesResponseType(typeof(HouseImageResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HouseImageResponse>> Upload(int houseId, [FromForm] UploadImageForm? form)
    {
        // Degenerate multipart bodies bind to no form at all: that is simply
        // "no file was uploaded" from the caller's point of view.
        var file = form?.File;

        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its images."));
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(ErrorResponseExtensions.Plain("No file was uploaded."));
        }

        if (file.Length > _uploadsOptions.MaxFileSizeBytes)
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                $"The file is too large; at most {_uploadsOptions.MaxFileSizeBytes / (1024 * 1024)} MB are accepted."));
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(extension) ||
            !_uploadsOptions.AllowedExtensions.Contains(extension, StringComparer.Ordinal))
        {
            return BadRequest(ErrorResponseExtensions.Plain(
                $"Unsupported image type; allowed types are: {string.Join(", ", _uploadsOptions.AllowedExtensions)}."));
        }

        var storedName = $"{Guid.NewGuid():N}{extension}";
        string url;
        await using (var content = file.OpenReadStream())
        {
            url = await _storage.SaveAsync(houseId, storedName, content);
        }

        // The first image of the house becomes the primary one automatically.
        var isFirstImage = !await _db.HouseImages.AnyAsync(image => image.HouseId == houseId);

        var image = new HouseImage
        {
            HouseId = houseId,
            FileName = file.FileName,
            StoredName = storedName,
            Url = url,
            IsPrimary = isFirstImage,
            CreatedAt = DateTime.UtcNow,
        };

        _db.HouseImages.Add(image);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToResponse(image));
    }

    /// <summary>
    /// Deletes an image of a house: both the image record and the stored file are removed.
    /// When the deleted image was the primary one, the oldest remaining image of the house
    /// automatically becomes the new primary image (or the house is left without one when
    /// no images remain).
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="imageId">Id of the image to delete.</param>
    /// <returns>No content on success.</returns>
    /// <response code="204">The image was deleted.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house or image with the given ids exists.</response>
    [HttpDelete("{imageId:int}")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int houseId, int imageId)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its images."));
        }

        var image = await _db.HouseImages.FirstOrDefaultAsync(existing =>
            existing.Id == imageId && existing.HouseId == houseId);
        if (image is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Image not found."));
        }

        var wasPrimary = image.IsPrimary;
        _db.HouseImages.Remove(image);

        if (wasPrimary)
        {
            // Defined rule: the oldest remaining image becomes the new primary image.
            var replacement = await _db.HouseImages
                .Where(existing => existing.HouseId == houseId && existing.Id != image.Id)
                .OrderBy(existing => existing.CreatedAt)
                .ThenBy(existing => existing.Id)
                .FirstOrDefaultAsync();
            if (replacement is not null)
            {
                replacement.IsPrimary = true;
            }
        }

        await _db.SaveChangesAsync();

        // Remove the stored file after the database record is gone.
        _storage.Delete(houseId, image.StoredName);

        return NoContent();
    }

    /// <summary>
    /// Sets an image of the house as the primary (cover) image. The previous primary image
    /// loses its flag automatically, so exactly one primary image exists at any moment.
    /// </summary>
    /// <param name="houseId">Id of the house.</param>
    /// <param name="imageId">Id of the image to promote to primary.</param>
    /// <returns>The updated image.</returns>
    /// <response code="200">The image is now the primary image of the house.</response>
    /// <response code="401">No valid authentication token was provided.</response>
    /// <response code="403">The house belongs to another owner, or the account is not a house owner.</response>
    /// <response code="404">No house or image with the given ids exists.</response>
    [HttpPost("{imageId:int}/primary")]
    [Authorize(Policy = Policies.OwnerOnly)]
    [ProducesResponseType(typeof(HouseImageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HouseImageResponse>> SetPrimary(int houseId, int imageId)
    {
        var house = await _db.Houses.FindAsync(houseId);
        if (house is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("House not found."));
        }

        var userId = User.GetUserId();
        if (house.OwnerId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ErrorResponseExtensions.Plain("Only the owner of the house can manage its images."));
        }

        var image = await _db.HouseImages.FirstOrDefaultAsync(existing =>
            existing.Id == imageId && existing.HouseId == houseId);
        if (image is null)
        {
            return NotFound(ErrorResponseExtensions.Plain("Image not found."));
        }

        // Clear the previous primary flag so that exactly one primary image remains.
        var previousPrimary = await _db.HouseImages.FirstOrDefaultAsync(existing =>
            existing.HouseId == houseId && existing.IsPrimary && existing.Id != imageId);
        if (previousPrimary is not null)
        {
            previousPrimary.IsPrimary = false;
        }

        image.IsPrimary = true;
        await _db.SaveChangesAsync();

        return Ok(ToResponse(image));
    }

    internal static HouseImageResponse ToResponse(HouseImage image) =>
        new(image.Id, image.HouseId, image.FileName, image.Url, image.IsPrimary, image.CreatedAt);

    /// <summary>
    /// Answers requests whose multipart body is unreadable (empty or malformed forms, recorded
    /// by the framework as "Failed to read the request form") with "No file was uploaded."
    /// instead of the cryptic "Validation failed" that [ApiController] would produce. Runs with
    /// an order earlier than the automatic model-state filter (-2000), and short-circuits the
    /// action because such requests bind no arguments at all (the binding pipeline stops when
    /// the form cannot be read).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    private sealed class TolerateUnreadableFormAttribute : ActionFilterAttribute
    {
        private const string UnreadableFormError = "Failed to read the request form";

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var unreadable = context.ModelState.Values
                .Any(entry => entry.Errors.Any(error =>
                    error.ErrorMessage.Contains(UnreadableFormError, StringComparison.OrdinalIgnoreCase)));
            if (unreadable)
            {
                // An empty (not null) errors object keeps the response shape consistent for
                // clients that inspect the field-error map.
                context.Result = new BadRequestObjectResult(
                    new ErrorResponse("No file was uploaded.", new Dictionary<string, string[]>()));
            }
        }
    }
}
