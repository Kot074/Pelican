using System.ComponentModel.DataAnnotations;

namespace Pelican.Users.DTOs;

public class LoginRequest
{
    [Required]
    public string Phone { get; set; } = string.Empty;
    
    [Required]
    public string Password { get; set; } = string.Empty;
    
    public bool RememberMe { get; set; }
}
