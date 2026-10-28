namespace Pelican.Proxy.Ftp.Services.FtpService;

/// <summary>
/// РћРїС†РёРё РєРѕРЅС„РёРіСѓСЂР°С†РёРё FTP-СЃРµСЂРІРёСЃР°
/// </summary>
public class FtpServiceOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 21;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Encoding { get; set; } = "UTF-8";
    public string RootPath { get; set; } = "/";
}
