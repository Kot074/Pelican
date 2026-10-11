using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Models;

public class SectionUpdateDto
{
    [Required(ErrorMessage = "Title is required")]
    [StringLength(200, ErrorMessage = "Title must not exceed 200 characters")]
    public string Title { get; set; } = string.Empty;

    [StringLength(5000, ErrorMessage = "Description must not exceed 5000 characters")]
    public string? Description { get; set; }
}
