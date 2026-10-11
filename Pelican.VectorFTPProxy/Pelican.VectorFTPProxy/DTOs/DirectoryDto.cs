namespace Pelican.VectorFTPProxy.DTOs;

/// <summary>
/// DTO для информации о каталоге
/// </summary>
public record DirectoryDto(
    string Path,
    string Name,
    DateTime? Created,
    DateTime? Modified,
    long? Size
);
