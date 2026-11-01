using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Models;

public class ContentItemDto
{
    public int Id { get; set; }

    [StringLength(500, ErrorMessage = "Title must not exceed 500 characters")]
    public string Title { get; set; } = string.Empty;

    public string FileUrl { get; set; } = string.Empty;
}
