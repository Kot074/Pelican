using FluentFTP;
using Microsoft.Extensions.Options;
using Pelican.Proxy.Ftp.DTOs;
using ILogger = Serilog.ILogger;

namespace Pelican.Proxy.Ftp.Services.FtpService;

/// <summary>
/// Р РµР°Р»РёР·Р°С†РёСЏ СЃРµСЂРІРёСЃР° РґР»СЏ СЂР°Р±РѕС‚С‹ СЃ FTP-СЃРµСЂРІРµСЂРѕРј
/// </summary>
public class FtpService : IFtpService, IDisposable
{
    private readonly FtpServiceOptions _options;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _uploadLock = new(1, 1);
    private FtpClient? _client;
    private bool _isConnected;

    public FtpService(
        IOptionsMonitor<FtpServiceOptions> options,
        ILogger logger)
    {
        _options = options.CurrentValue;
        _logger = logger.ForContext<FtpService>();
    }

    public bool ConnectAsync()
    {
        try
        {
            if (_client != null && _isConnected)
            {
                return true;
            }

            _client = new FtpClient();
            _client.Host = _options.Host;
            _client.Port = _options.Port;
            _client.Credentials = new System.Net.NetworkCredential(_options.Username, _options.Password);

            _client.Connect();
            _isConnected = true;

            _logger.Information("Connected to FTP server: {Host}:{Port}", _options.Host, _options.Port);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to connect to FTP server");
            return false;
        }
    }

    public Task<bool> DirectoryExistsAsync(string path)
    {
        EnsureConnected();
        try
        {
            return Task.FromResult(_client!.DirectoryExists(path));
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error checking directory existence: {Path}", path);
            return Task.FromResult(false);
        }
    }

    public Task<bool> CreateDirectoryAsync(string path)
    {
        EnsureConnected();
        try
        {
            // РЎРѕР·РґР°С‘Рј СЂРѕРґРёС‚РµР»СЊСЃРєРёРµ РєР°С‚Р°Р»РѕРіРё, РµСЃР»Рё РѕРЅРё РЅРµ СЃСѓС‰РµСЃС‚РІСѓСЋС‚
            var parentPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parentPath) && parentPath != _options.RootPath && parentPath != "/")
            {
                var parentExists = _client!.DirectoryExists(parentPath);
                if (!parentExists)
                {
                    return CreateDirectoryAsync(parentPath);
                }
            }

            _client!.CreateDirectory(path);
            _logger.Information("Directory created: {Path}", path);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error creating directory: {Path}", path);
            return Task.FromResult(false);
        }
    }

    public Task<bool> DeleteDirectoryAsync(string path)
    {
        EnsureConnected();
        try
        {
            _client!.DeleteDirectory(path);
            _logger.Information("Directory deleted: {Path}", path);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting directory: {Path}", path);
            return Task.FromResult(false);
        }
    }

    public Task<List<DirectoryEntryDto>> GetChildrenAsync(string path)
    {
        EnsureConnected();
        try
        {
            var entries = _client!.GetListing(path);
            var children = new List<DirectoryEntryDto>();

            foreach (var entry in entries)
            {
                if (entry.Type == FtpObjectType.Directory)
                {
                    children.Add(new DirectoryEntryDto(
                        Path: entry.FullName,
                        Name: entry.Name,
                        Created: entry.Created,
                        Modified: entry.Modified,
                        Size: null,
                        Type: DirectoryEntryType.Directory,
                        ContentType: null
                    ));
                }
                else if (entry.Type == FtpObjectType.File)
                {
                    var extension = Path.GetExtension(entry.Name);
                    children.Add(new DirectoryEntryDto(
                        Path: entry.FullName,
                        Name: entry.Name,
                        Created: entry.Created,
                        Modified: entry.Modified,
                        Size: entry.Size,
                        Type: DirectoryEntryType.File,
                        ContentType: GetContentType(extension)
                    ));
                }
            }

            _logger.Information("Retrieved {Count} children for directory: {Path}", children.Count, path);
            return Task.FromResult(children);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting children for directory: {Path}", path);
            return Task.FromResult(new List<DirectoryEntryDto>());
        }
    }

    public Task<bool> FileExistsAsync(string path)
    {
        EnsureConnected();
        try
        {
            return Task.FromResult(_client!.FileExists(path));
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error checking file existence: {Path}", path);
            return Task.FromResult(false);
        }
    }

    public Task<FileDto?> GetFileAsync(string path)
    {
        EnsureConnected();
        try
        {
            var exists = _client!.FileExists(path);
            if (!exists)
            {
                return Task.FromResult<FileDto?>(null);
            }

            var info = _client.GetObjectInfo(path);
            var fileName = Path.GetFileName(path);
            var extension = Path.GetExtension(fileName);
            var contentType = GetContentType(extension);

            var fileDto = new FileDto(
                Path: path,
                Name: fileName,
                Size: info.Size,
                Modified: info.Modified,
                ContentType: contentType
            );
            return Task.FromResult<FileDto?>(fileDto);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting file info: {Path}", path);
            return Task.FromResult<FileDto?>(null);
        }
    }

    public async Task<FileUploadResult> UploadFileAsync(
        string remotePath, Stream content, bool overwrite, CancellationToken cancellationToken)
    {
        using var memoryStream = new MemoryStream();
        await content.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;

        await _uploadLock.WaitAsync(cancellationToken);
        try
        {
            EnsureConnected();
            // Р”РѕР±Р°РІР»СЏРµРј RootPath РєР°Рє РїСЂРµС„РёРєСЃ Рє РїСѓС‚Рё
            var fullPath = remotePath.StartsWith(_options.RootPath)
                ? remotePath
                : Path.Combine(_options.RootPath.TrimEnd('/'), remotePath.TrimStart('/'));

            // РЎРѕР·РґР°С‘Рј СЂРѕРґРёС‚РµР»СЊСЃРєРёР№ РєР°С‚Р°Р»РѕРі, РµСЃР»Рё РѕРЅ РЅРµ СЃСѓС‰РµСЃС‚РІСѓРµС‚
            var parentDir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                var dirExists = _client!.DirectoryExists(parentDir);
                if (!dirExists)
                {
                    _client!.CreateDirectory(parentDir);
                }
            }

            var existsMode = overwrite ? FtpRemoteExists.Overwrite : FtpRemoteExists.Skip;
            var status = _client!.UploadStream(memoryStream, fullPath, existsMode);
            if (status != FtpStatus.Success)
            {
                return status == FtpStatus.Skipped && !overwrite
                    ? FileUploadResult.AlreadyExists
                    : FileUploadResult.Failed;
            }

            _logger.Information("File uploaded: {Path}", remotePath);
            return FileUploadResult.Uploaded;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error uploading file: {Path}", remotePath);
            return FileUploadResult.Failed;
        }
        finally
        {
            _uploadLock.Release();
        }
    }

    public Task<Stream?> DownloadFileAsync(string path)
    {
        EnsureConnected();
        try
        {
            var exists = _client!.FileExists(path);
            if (!exists)
            {
                return Task.FromResult<Stream?>(null);
            }

            var memoryStream = new MemoryStream();
            _client!.DownloadStream(memoryStream, path);
            memoryStream.Position = 0;
            _logger.Information("File downloaded: {Path}", path);
            return Task.FromResult<Stream?>(memoryStream);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error downloading file: {Path}", path);
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task<bool> DeleteFileAsync(string path)
    {
        EnsureConnected();
        try
        {
            _client!.DeleteFile(path);
            _logger.Information("File deleted: {Path}", path);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting file: {Path}", path);
            return Task.FromResult(false);
        }
    }

    public void DisconnectAsync()
    {
        if (_client != null && _isConnected)
        {
            try
            {
                _client.Disconnect();
                _isConnected = false;
                _logger.Information("Disconnected from FTP server");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error disconnecting from FTP server");
            }
        }
    }

    public void Dispose()
    {
        DisconnectAsync();
        _client?.Dispose();
        _uploadLock.Dispose();
    }

    private void EnsureConnected()
    {
        if (!_isConnected)
        {
            var connected = ConnectAsync();
            if (!connected)
            {
                throw new InvalidOperationException("Failed to connect to FTP server");
            }
        }
    }

    private static string GetContentType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".html" or ".htm" => "text/html",
            ".css" => "text/css",
            ".js" => "application/javascript",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".pdf" => "application/pdf",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }
}
