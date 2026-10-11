using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Models;

public class FileName
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class FileNameCreateDto
{
    [Required(ErrorMessage = "Name is required")]
    [StringLength(255, ErrorMessage = "Name must not exceed 255 characters")]
    public string Name { get; set; } = string.Empty;
}

public class FileNameUpdateDto
{
    [StringLength(255, ErrorMessage = "Name must not exceed 255 characters")]
    public string? Name { get; set; }
}

public class FileNameDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
