using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Models;

public class CategoryCreateDto
{
    [Required(ErrorMessage = "Title is required")]
    [StringLength(200, ErrorMessage = "Title must not exceed 200 characters")]
    public string Title { get; set; } = string.Empty;

    public int SectionId { get; set; }
}

/// <summary>
/// DTO для отправки на прокси — section как строка
/// </summary>
public class CategoryCreateProxyDto
{
    [System.Text.Json.Serialization.JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("section")]
    public string Section { get; set; } = string.Empty;
}
