namespace Pelican.VectorFTPProxy.DTOs;

/// <summary>
/// Тип элемента каталога
/// </summary>
public enum DirectoryEntryType
{
    Directory,
    File
}

/// <summary>
/// Элемент каталога (каталог или файл)
/// </summary>
public record DirectoryEntryDto(
    string Path,
    string Name,
    DateTime? Created,
    DateTime? Modified,
    long? Size,
    DirectoryEntryType Type,
    string? ContentType
);
