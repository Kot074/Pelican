namespace Pelican.Events.Models;

public class EventDto
{
    public int SectionId { get; set; }
    public int CategoryId { get; set; }
    public string CategoryTitle { get; set; } = string.Empty;
    public string SectionTitle { get; set; } = string.Empty;
    public List<ContentItemDto> ContentItems { get; set; } = new();
}
