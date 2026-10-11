namespace Pelican.Events.Models;

/// <summary>
/// Настройки для FTP-сервиса загрузки файлов.
/// </summary>
public class FtpSettings
{
    public const string SectionName = "FtpSettings";

    public string BasePath { get; set; } = "/images/pelican";
    public string DatePathFormat { get; set; } = "yyyy-MM-dd";
    public int MaxFileNameLength { get; set; } = 200;
}
