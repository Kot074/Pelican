using System.ComponentModel.DataAnnotations;

namespace Pelican.Users.DTOs;

public class CreateUserRequest
{
    [Required]
    public string Name { get; set; } = string.Empty;
    
    [Required]
    public string LastName { get; set; } = string.Empty;
    
    public string Patronymic { get; set; } = string.Empty;
    
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;
    
    [Required]
    public string Phone { get; set; } = string.Empty;
    
    [Required]
    public string Password { get; set; } = string.Empty;
    
    public string Role { get; set; } = "User";
    public DateOnly? Birthday { get; set; }
}
