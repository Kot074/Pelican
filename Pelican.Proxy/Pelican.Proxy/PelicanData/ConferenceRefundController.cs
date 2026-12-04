using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data/conferences")]
public sealed class ConferenceRefundController(PelicanDataDbContext database) : ControllerBase
{
    private static readonly string[] Kinds = ["Диплом", "Сборник", "Справка"];
    private static readonly string[] Reasons = ["Истек срок хранения", "Адресат по указанному адресу не проживает", "Другое"];

    [HttpGet("refunds")]
    public async Task<IActionResult> List([FromQuery] ConferenceRefundFilter filter, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!filter.IsValid) return BadRequest();
        return Ok(await filter.Apply(database.Set<ConferenceRefund>().AsNoTracking()).ToListAsync(ct));
    }

    [HttpGet("refunds/pdf")]
    public async Task<IActionResult> Export([FromQuery] ConferenceRefundFilter filter, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!filter.IsValid) return BadRequest();
        var rows = await filter.Apply(database.Set<ConferenceRefund>().AsNoTracking()).ToListAsync(ct);
        return File(ConferenceRefundPdf.Create(rows, ct), "application/pdf", "Реестр возвратов.pdf");
    }

    [HttpPost("{conferenceId:guid}/papers/{paperId:guid}/refunds")]
    public async Task<IActionResult> Create(Guid conferenceId, Guid paperId, ConferenceRefundInput input, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!IsValid(input)) return BadRequest();
        var source = await (
            from paper in database.Set<ConferencePaper>()
            join conference in database.Set<ConferenceEntity>() on paper.ConferenceId equals conference.Id
            join author in database.Set<ConsumerEntity>() on paper.AuthorId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            where paper.Id == paperId && paper.ConferenceId == conferenceId
            select new { Paper = paper, Conference = conference, Author = author }).AsNoTracking().SingleOrDefaultAsync(ct);
        if (source is null) return NotFound();
        if (source.Conference.Archived) return Conflict();

        var names = source.Paper.AuthorName.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        var item = new ConferenceRefund
        {
            Id = Guid.NewGuid(),
            PaperId = paperId,
            LastName = source.Author?.LastName ?? names.ElementAtOrDefault(0) ?? "",
            FirstName = source.Author?.FirstName ?? names.ElementAtOrDefault(1) ?? "",
            Patronymic = source.Author is null ? names.ElementAtOrDefault(2) : source.Author.Patronymic,
            Conference = source.Conference.Name,
            RegistrationDate = source.Paper.ReceivedAt.Date
        };
        Apply(item, input);
        item.DeliveryDate = null;
        item.Npi = null;
        database.Add(item);
        await database.SaveChangesAsync(ct);
        return StatusCode(201, item);
    }

    [HttpPut("refunds/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, ConferenceRefundInput input, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!IsValid(input)) return BadRequest();
        var item = await database.Set<ConferenceRefund>().FindAsync([id], ct);
        if (item is null) return NotFound();
        Apply(item, input);
        await database.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("refunds/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        await database.Set<ConferenceRefund>().Where(item => item.Id == id).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private static bool IsValid(ConferenceRefundInput input) =>
        input.Kinds.All(Kinds.Contains) && Reasons.Contains(input.Reason)
        && (input.Reason != "Другое" || !string.IsNullOrWhiteSpace(input.OtherReason))
        && (input.Amount is null || decimal.Round(input.Amount.Value, 2) == input.Amount)
        && (input.DispatchDate is null || input.DispatchDate.Value.Year >= 1000)
        && (input.RefundDate is null || input.RefundDate.Value.Year >= 1000)
        && (input.DeliveryDate is null || input.DeliveryDate.Value.Year >= 1000);

    private static void Apply(ConferenceRefund item, ConferenceRefundInput input)
    {
        item.Number = input.Number.Trim();
        item.Kind = string.Join(", ", Kinds.Where(input.Kinds.Contains));
        item.DispatchDate = input.DispatchDate?.ToDateTime(TimeOnly.MinValue);
        item.RefundDate = input.RefundDate?.ToDateTime(TimeOnly.MinValue);
        item.DeliveryDate = input.DeliveryDate?.ToDateTime(TimeOnly.MinValue);
        item.Amount = input.Amount;
        item.Reason = input.Reason;
        item.OtherReason = input.Reason == "Другое" ? input.OtherReason?.Trim() : null;
        item.Npi = input.Npi?.Trim();
    }
}
