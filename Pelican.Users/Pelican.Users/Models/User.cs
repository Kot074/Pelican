namespace Pelican.Users.Models;

public class User
{
    public Guid Id { get; set; }
    
    public string Name { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Patronymic { get; set; } = string.Empty;
    
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public DateOnly? Birthday { get; set; }
    
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
