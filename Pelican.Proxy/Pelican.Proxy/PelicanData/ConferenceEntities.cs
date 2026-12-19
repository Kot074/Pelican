namespace Pelican.Proxy.PelicanData;

public sealed class ConferenceEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public bool Archived { get; set; }
    public DateOnly? EventDate { get; set; }
    public Guid? BannerId { get; set; }
}

public sealed class ConferencePaper
{
    public Guid Id { get; set; }
    public Guid ConferenceId { get; set; }
    public string IncomingNumber { get; set; } = "";
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = "";
    public Guid ProcessorId { get; set; }
    public string ProcessorName { get; set; } = "";
    public DateTime ReceivedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string Details { get; set; } = "";
}
