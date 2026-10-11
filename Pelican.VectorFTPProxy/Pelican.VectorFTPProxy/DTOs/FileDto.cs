namespace Pelican.VectorFTPProxy.DTOs;

/// <summary>
/// DTO для информации о файле
/// </summary>
public record FileDto(
    string Path,
    string Name,
    long Size,
    DateTime Modified,
    string? ContentType
);
