namespace Pelican.Events.Models;

public class FileUploadRequest
{
    public IFormFile File { get; set; } = default!;
}
