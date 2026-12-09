using Pelican.Proxy.Ftp.DTOs;

namespace Pelican.Proxy.Ftp.Services.FtpService;

public enum FileUploadResult
{
    Uploaded,
    AlreadyExists,
    Failed
}

/// <summary>
/// РЎРµСЂРІРёСЃ РґР»СЏ СЂР°Р±РѕС‚С‹ СЃ FTP-СЃРµСЂРІРµСЂРѕРј
/// </summary>
public interface IFtpService
{
    /// <summary>
    /// РџСЂРѕРІРµСЂРёС‚СЊ СЃРѕРµРґРёРЅРµРЅРёРµ СЃ FTP-СЃРµСЂРІРµСЂРѕРј
    /// </summary>
    bool ConnectAsync();

    /// <summary>
    /// РџСЂРѕРІРµСЂРёС‚СЊ СЃСѓС‰РµСЃС‚РІРѕРІР°РЅРёРµ РєР°С‚Р°Р»РѕРіР°
    /// </summary>
    Task<bool> DirectoryExistsAsync(string path);

    /// <summary>
    /// РЎРѕР·РґР°С‚СЊ РєР°С‚Р°Р»РѕРі
    /// </summary>
    Task<bool> CreateDirectoryAsync(string path);

    /// <summary>
    /// РЈРґР°Р»РёС‚СЊ РєР°С‚Р°Р»РѕРі
    /// </summary>
    Task<bool> DeleteDirectoryAsync(string path);

    /// <summary>
    /// РџРѕР»СѓС‡РёС‚СЊ РґРѕС‡РµСЂРЅРёРµ СЌР»РµРјРµРЅС‚С‹ РєР°С‚Р°Р»РѕРіР° (РєР°С‚Р°Р»РѕРіРё Рё С„Р°Р№Р»С‹)
    /// </summary>
    Task<List<DirectoryEntryDto>> GetChildrenAsync(string path);

    /// <summary>
    /// РџСЂРѕРІРµСЂРёС‚СЊ СЃСѓС‰РµСЃС‚РІРѕРІР°РЅРёРµ С„Р°Р№Р»Р°
    /// </summary>
    Task<bool> FileExistsAsync(string path);

    /// <summary>
    /// РџРѕР»СѓС‡РёС‚СЊ РёРЅС„РѕСЂРјР°С†РёСЋ Рѕ С„Р°Р№Р»Рµ
    /// </summary>
    Task<FileDto?> GetFileAsync(string path);

    /// <summary>
    /// Р—Р°РіСЂСѓР·РёС‚СЊ С„Р°Р№Р» РЅР° FTP-СЃРµСЂРІРµСЂ
    /// </summary>
    Task<FileUploadResult> UploadFileAsync(string remotePath, Stream content, bool overwrite, CancellationToken cancellationToken);

    /// <summary>
    /// РЎРєР°С‡Р°С‚СЊ С„Р°Р№Р» СЃ FTP-СЃРµСЂРІРµСЂР°
    /// </summary>
    Task<Stream?> DownloadFileAsync(string path);

    /// <summary>
    /// РЈРґР°Р»РёС‚СЊ С„Р°Р№Р» СЃ FTP-СЃРµСЂРІРµСЂР°
    /// </summary>
    Task<bool> DeleteFileAsync(string path);

    /// <summary>
    /// Р—Р°РєСЂС‹С‚СЊ СЃРѕРµРґРёРЅРµРЅРёРµ
    /// </summary>
    void DisconnectAsync();
}
