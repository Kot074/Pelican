using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Email;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data/conferences")]
public sealed class ConferenceRefundController(PelicanDataDbContext database) : ControllerBase
{
    private static readonly string[] Kinds = ["Диплом", "Сборник", "Справка"];
    private static readonly string[] Reasons = ["Истек срок хранения", "Адресат по указанному адресу не проживает", "Другое"];
    private const string AmountExceeded = "Сумма всех возвратов превышает общую сумму доклада.";

    [HttpGet("refunds")]
    public async Task<IActionResult> List([FromQuery] ConferenceRefundFilter filter, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!filter.IsValid) return BadRequest();
        return Ok(await ReadRegistryAsync(filter, ct));
    }

    [HttpGet("refunds/pdf")]
    public async Task<IActionResult> Export([FromQuery] ConferenceRefundFilter filter, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!filter.IsValid) return BadRequest();
        var rows = await ReadRegistryAsync(filter, ct);
        return File(ConferenceRefundPdf.Create(rows, ct), "application/pdf", "Реестр возвратов.pdf");
    }

    internal async Task<ConferenceRefund[]> ReadRegistryAsync(ConferenceRefundFilter filter, CancellationToken ct)
    {
        var sources = await ReadRegistryQuery(filter).ToListAsync(ct);
        foreach (var source in sources)
            source.Refund.SourceKind = source.SourceKind;

        return sources.Select(source => source.Refund)
            .OrderByDescending(item => BigInteger.TryParse(item.Number, NumberStyles.None,
                CultureInfo.InvariantCulture, out var number) ? number : (BigInteger?)null)
            .ThenByDescending(item => item.RegistrationDate)
            .ThenBy(item => item.Id)
            .ToArray();
    }

    internal IQueryable<RefundSource> ReadRegistryQuery(ConferenceRefundFilter filter)
    {
        var query =
            from refund in filter.Apply(database.Set<ConferenceRefund>().AsNoTracking())
            join paper in database.Set<ConferencePaper>() on refund.PaperId equals paper.Id into papers
            from paper in papers.DefaultIfEmpty()
            join source in database.Set<ConferenceEntity>() on paper.ConferenceId equals source.Id into sources
            from source in sources.DefaultIfEmpty()
            select new RefundSource
            {
                Refund = refund,
                SourceKind = source.Kind == ConferenceKinds.Conference || source.Kind == ConferenceKinds.ElectronicEdition
                    ? source.Kind
                    : ConferenceRefundFilter.OtherSource
            };

        return filter.SourceKind is { } kind ? query.Where(source => source.SourceKind == kind) : query;
    }

    internal sealed class RefundSource
    {
        public required ConferenceRefund Refund { get; init; }
        public required string SourceKind { get; init; }
    }

    [HttpPost("{conferenceId:guid}/papers/{paperId:guid}/refunds")]
    public async Task<IActionResult> Create(Guid conferenceId, Guid paperId, ConferenceRefundInput input, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!IsValid(input)) return BadRequest();
        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var conference = await ConferenceDataController.LockConference(database, conferenceId, ct);
        if (conference is null) return NotFound();
        if (conference.Archived) return Conflict();

        var source = await (
            from paper in database.Set<ConferencePaper>()
            join author in database.Set<ConsumerEntity>() on paper.AuthorId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            where paper.Id == paperId && paper.ConferenceId == conferenceId
            select new { Paper = paper, Author = author }).AsNoTracking().SingleOrDefaultAsync(ct);
        if (source is null) return NotFound();
        if (await ExceedsPaperTotal(source.Paper, input.Amount, null, ct))
            return UnprocessableEntity(new { message = AmountExceeded });

        var recipient = source.Author?.Email?.Trim();
        if (string.IsNullOrEmpty(recipient) || !EmailSettings.IsMailbox(recipient))
            return UnprocessableEntity(new { message = "В карточке автора нет корректного e-mail." });

        var names = source.Paper.AuthorName.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        var item = new ConferenceRefund
        {
            Id = Guid.NewGuid(),
            PaperId = paperId,
            LastName = source.Author?.LastName ?? names.ElementAtOrDefault(0) ?? "",
            FirstName = source.Author?.FirstName ?? names.ElementAtOrDefault(1) ?? "",
            Patronymic = source.Author is null ? names.ElementAtOrDefault(2) : source.Author.Patronymic,
            Conference = conference.Name,
            SourceKind = conference.Kind,
            RegistrationDate = source.Paper.ReceivedAt.Date
        };
        Apply(item, input);
        item.DeliveryDate = null;
        item.Status = null;
        item.Number = await AllocateNumberAsync(ct);
        var template = await RefundNotificationContent.LoadAsync(database, ct, conference.Kind);
        var paperFields = await PaperReceiptFields.Resolve(database, source.Paper, conference.Name,
            template.UsesField("coauthors"), ct);
        var fields = RefundNotificationContent.Resolve(item, paperFields);
        var email = template.MapOperations(operations => PaperReceiptContent.Render(operations, fields));
        if (!PaperReceiptEmail.HasContent(email.Operations))
            return UnprocessableEntity(new { message = "Письмо по шаблону уведомления о возврате пусто." });

        database.Add(item);
        database.Add(new PaymentNotification
        {
            Id = Guid.NewGuid(),
            PaperId = paperId,
            RefundId = item.Id,
            Recipient = recipient,
            Operations = email.Write(),
            AvailableAt = DateTime.UtcNow
        });
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(201, item);
    }

    [HttpGet("refunds/next-number")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PreviewNumber(CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        return Ok(new { number = await ReadNextNumberAsync(forUpdate: false, ct) });
    }

    private async Task<string> AllocateNumberAsync(CancellationToken ct)
    {
        var number = await ReadNextNumberAsync(forUpdate: true, ct);
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE pelican_conferences_refund_counter SET LastNumber = {number} WHERE Id = 1", ct);
        return number;
    }

    private async Task<string> ReadNextNumberAsync(bool forUpdate, CancellationToken ct)
    {
        const string select = "SELECT LastNumber FROM pelican_conferences_refund_counter WHERE Id = 1";
        var counter = await database.Database.SqlQueryRaw<string>(forUpdate ? select + " FOR UPDATE" : select)
            .ToListAsync(ct);
        var next = BigInteger.Parse(counter.Single(), CultureInfo.InvariantCulture) + BigInteger.One;
        return next.ToString(CultureInfo.InvariantCulture);
    }

    [HttpPut("refunds/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, ConferenceRefundInput input, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!IsValid(input)) return BadRequest();
        var refunds = database.Set<ConferenceRefund>();
        var papers = database.Set<ConferencePaper>();
        var conferenceId = await (
            from refund in refunds
            join paper in papers on refund.PaperId equals paper.Id
            where refund.Id == id
            select (Guid?)paper.ConferenceId).SingleOrDefaultAsync(ct);

        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        if (conferenceId is { } linkedConferenceId &&
            await ConferenceDataController.LockConference(database, linkedConferenceId, ct) is null)
            return NotFound();

        var item = await refunds.SingleOrDefaultAsync(refund => refund.Id == id, ct);
        if (item is null) return NotFound();
        if (conferenceId.HasValue && item.Amount != input.Amount)
        {
            var paper = await papers.AsNoTracking().SingleOrDefaultAsync(paper => paper.Id == item.PaperId, ct);
            if (paper is not null && await ExceedsPaperTotal(paper, input.Amount, id, ct))
                return UnprocessableEntity(new { message = AmountExceeded });
        }
        Apply(item, input);
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private async Task<bool> ExceedsPaperTotal(ConferencePaper paper, decimal? amount, Guid? excludedRefundId,
        CancellationToken ct)
    {
        var details = JsonSerializer.Deserialize<PaperDetails>(paper.Details, JsonSerializerOptions.Web)!;
        var total = ConferencePricing.Calculate(details.Costs, details.Pages).Total;
        var recordedAmount = await database.Set<ConferenceRefund>()
            .Where(item => item.PaperId == paper.Id && item.Id != excludedRefundId)
            .SumAsync(item => item.Amount, ct);
        return (recordedAmount ?? 0m) + (amount ?? 0m) > total;
    }

    [HttpDelete("refunds/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        // Older MySQL versions do not support the DELETE table alias generated by ExecuteDelete.
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM pelican_conferences_refunds WHERE Id = {id}", ct);
        return NoContent();
    }

    private static bool IsValid(ConferenceRefundInput input) =>
        input.Kinds.All(Kinds.Contains) && Reasons.Contains(input.Reason)
        && (input.Reason != "Другое" || !string.IsNullOrWhiteSpace(input.OtherReason))
        && (input.Amount is null || decimal.Round(input.Amount.Value, 2) == input.Amount)
        && (input.DispatchDate is null || input.DispatchDate.Value.Year >= 1000)
        && (input.RefundDate is null || input.RefundDate.Value.Year >= 1000)
        && (input.DeliveryDate is null || input.DeliveryDate.Value.Year >= 1000)
        && (input.Status is null or "" or "Отправлено" or "Списано по истечению срока" or "Уничтожено по заявлению");

    private static void Apply(ConferenceRefund item, ConferenceRefundInput input)
    {
        item.Kind = string.Join(", ", Kinds.Where(input.Kinds.Contains));
        item.DispatchDate = input.DispatchDate?.ToDateTime(TimeOnly.MinValue);
        item.RefundDate = input.RefundDate?.ToDateTime(TimeOnly.MinValue);
        item.DeliveryDate = input.DeliveryDate?.ToDateTime(TimeOnly.MinValue);
        item.Amount = input.Amount;
        item.Reason = input.Reason;
        item.OtherReason = input.Reason == "Другое" ? input.OtherReason?.Trim() : null;
        item.Npi = input.Npi?.Trim();
        item.Status = string.IsNullOrEmpty(input.Status) ? null : input.Status;
    }
}
