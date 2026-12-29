namespace Pelican.Proxy.PelicanData;

public static class ConferenceKinds
{
    public const string Conference = "conference";
    public const string ElectronicEdition = "electronic-edition";

    public static bool IsSupported(string kind) => kind is Conference or ElectronicEdition;
}

public sealed class ConferenceEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore]
    public string Kind { get; set; } = ConferenceKinds.Conference;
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
