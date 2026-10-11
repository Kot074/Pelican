using Pelican.VectorFTPProxy.DTOs;

namespace Pelican.VectorFTPProxy.Services.FtpService;

/// <summary>
/// Сервис для работы с FTP-сервером
/// </summary>
public interface IFtpService
{
    /// <summary>
    /// Проверить соединение с FTP-сервером
    /// </summary>
    bool ConnectAsync();

    /// <summary>
    /// Проверить существование каталога
    /// </summary>
    Task<bool> DirectoryExistsAsync(string path);

    /// <summary>
    /// Создать каталог
    /// </summary>
    Task<bool> CreateDirectoryAsync(string path);

    /// <summary>
    /// Удалить каталог
    /// </summary>
    Task<bool> DeleteDirectoryAsync(string path);

    /// <summary>
    /// Получить дочерние элементы каталога (каталоги и файлы)
    /// </summary>
    Task<List<DirectoryEntryDto>> GetChildrenAsync(string path);

    /// <summary>
    /// Проверить существование файла
    /// </summary>
    Task<bool> FileExistsAsync(string path);

    /// <summary>
    /// Получить информацию о файле
    /// </summary>
    Task<FileDto?> GetFileAsync(string path);

    /// <summary>
    /// Загрузить файл на FTP-сервер
    /// </summary>
    Task<bool> UploadFileAsync(string remotePath, Stream content);

    /// <summary>
    /// Скачать файл с FTP-сервера
    /// </summary>
    Task<Stream?> DownloadFileAsync(string path);

    /// <summary>
    /// Удалить файл с FTP-сервера
    /// </summary>
    Task<bool> DeleteFileAsync(string path);

    /// <summary>
    /// Закрыть соединение
    /// </summary>
    void DisconnectAsync();
}
