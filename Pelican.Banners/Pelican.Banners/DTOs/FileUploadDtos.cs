namespace Pelican.Banners.DTOs;

/// <summary>
/// DTO для запроса загрузки файла
/// </summary>
public class FileUploadRequest
{
    public IFormFile File { get; set; } = default!;
    public string? FileName { get; set; }
}

/// <summary>
/// DTO для ответа с путём к файлу
/// </summary>
public record FileUploadResponse(
    string Path
);
