namespace Pelican.Users.Common;

public class JwtSettings
{
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessExpirationMinutes { get; set; } = 15;
    public int RefreshExpirationDays { get; set; } = 7;
}
