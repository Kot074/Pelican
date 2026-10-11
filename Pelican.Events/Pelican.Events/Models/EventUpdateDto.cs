using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Models;

public class EventUpdateDto
{
    [StringLength(500, ErrorMessage = "CategoryTitle must not exceed 500 characters")]
    public string? CategoryTitle { get; set; }

    public List<ContentItemDto> ContentItems { get; set; } = new();
}
