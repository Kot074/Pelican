namespace Pelican.Users.DTOs;

public class RefreshResponse
{
    public string Token { get; set; }
    public string RefreshToken { get; set; }
    public DateTime ExpiresAt { get; set; }
}
