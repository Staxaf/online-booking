namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Multipart form of the image upload request (form field "file"). The uploaded file must be
/// a property of a form model bound with [FromForm]: Swashbuckle cannot describe a bare
/// [FromForm] IFormFile action parameter in OpenAPI and fails to generate the document
/// (see the Swashbuckle README, section "Handle forms and file uploads").
/// </summary>
public sealed class UploadImageForm
{
    /// <summary>The image file to upload.</summary>
    public IFormFile? File { get; set; }
}
