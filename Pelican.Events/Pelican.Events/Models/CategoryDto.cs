namespace Pelican.Events.Models;

public class CategoryDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int SectionId { get; set; }
}
