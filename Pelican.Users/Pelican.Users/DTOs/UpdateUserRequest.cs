using System.ComponentModel.DataAnnotations;

namespace Pelican.Users.DTOs;

public class UpdateUserRequest
{
    public string? Name { get; set; }
    public string? LastName { get; set; }
    public string? Patronymic { get; set; }
    
    [EmailAddress]
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Password { get; set; }
    public string? Role { get; set; }
    public DateOnly? Birthday { get; set; }
}
