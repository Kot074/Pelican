using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Models;

public class EventCreateDto
{
    [Required(ErrorMessage = "Title is required")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "Title must be between 5 and 500 characters")]
    public string Title { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "SectionId must be greater than 0")]
    public int SectionId { get; set; }

    public List<ContentItemDto> ContentItems { get; set; } = new();
}
