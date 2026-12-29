using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Pelican.Proxy.PelicanData;

public sealed class ConferenceRefund
{
    public Guid Id { get; set; }
    public Guid PaperId { get; set; }
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? Patronymic { get; set; }
    public string Conference { get; set; } = "";
    [NotMapped]
    public string SourceKind { get; set; } = ConferenceRefundFilter.OtherSource;
    public DateTime RegistrationDate { get; set; }
    public string Number { get; set; } = "";
    public string Kind { get; set; } = "";
    public DateTime? DispatchDate { get; set; }
    public DateTime? RefundDate { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public decimal? Amount { get; set; }
    public string Reason { get; set; } = "";
    public string? OtherReason { get; set; }
    public string? Npi { get; set; }
    public string? Status { get; set; }

    public string FullName => string.Join(" ", new[] { LastName.Trim(), Initial(FirstName), Initial(Patronymic) }
        .Where(part => !string.IsNullOrEmpty(part)));

    private static string? Initial(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : $"{name.TrimStart()[0]}.";
}

public sealed record ConferenceRefundInput(
    [Required, MinLength(1)] string[] Kinds,
    DateOnly? DispatchDate,
    DateOnly? RefundDate,
    [Range(typeof(decimal), "0", "9999999999.99")] decimal? Amount,
    [Required] string Reason,
    [StringLength(500)] string? OtherReason,
    DateOnly? DeliveryDate,
    [StringLength(150)] string? Npi,
    string? Status = null);

public sealed record ConferenceRefundFilter(
    string? Search, DateOnly? RegistrationFrom, DateOnly? RegistrationTo,
    DateOnly? RefundFrom, DateOnly? RefundTo, string? SourceKind = null)
{
    internal const string OtherSource = "other";

    internal bool IsValid => ValidRange(RegistrationFrom, RegistrationTo) && ValidRange(RefundFrom, RefundTo)
        && (SourceKind is null or OtherSource || ConferenceKinds.IsSupported(SourceKind));

    private static bool ValidRange(DateOnly? from, DateOnly? to) => from is null || to is null || from <= to;

    internal IQueryable<ConferenceRefund> Apply(IQueryable<ConferenceRefund> query)
    {
        foreach (var term in (Search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            query = query.Where(item => item.LastName.Contains(term) || item.FirstName.Contains(term)
                || (item.Patronymic != null && item.Patronymic.Contains(term)) || item.Conference.Contains(term));
        }

        if (RegistrationFrom is { } registrationFrom)
            query = query.Where(item => item.RegistrationDate >= registrationFrom.ToDateTime(TimeOnly.MinValue));
        if (RegistrationTo is { } registrationTo)
            query = query.Where(item => item.RegistrationDate <= registrationTo.ToDateTime(TimeOnly.MinValue));
        if (RefundFrom is { } refundFrom)
            query = query.Where(item => item.RefundDate >= refundFrom.ToDateTime(TimeOnly.MinValue));
        if (RefundTo is { } refundTo)
            query = query.Where(item => item.RefundDate <= refundTo.ToDateTime(TimeOnly.MinValue));

        return query;
    }
}
