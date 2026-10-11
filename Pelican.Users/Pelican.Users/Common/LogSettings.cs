namespace Pelican.Users.Common;

public class LogSettings
{
    public string LogDirectory { get; set; } = "logs";
    public int RetentionDays { get; set; } = 30;
}
