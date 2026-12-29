using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using Pelican.Proxy.Email;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data/conferences")]
public sealed class ConferenceDataController(PelicanDataDbContext database) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private bool CanWrite => User.IsInRole("Admin");

    [HttpGet]
    public async Task<IActionResult> List(bool archived, CancellationToken ct, [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        var items = await database.Set<ConferenceEntity>().AsNoTracking()
            .Where(item => item.Kind == kind && item.Archived == archived).OrderBy(item => item.Name).ToListAsync(ct);
        await ConferenceBannerDates.ResolveAsync(database, items, ct);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct, [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        var item = await database.Set<ConferenceEntity>().AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && item.Kind == kind, ct);
        if (item is null) return NotFound();
        await ConferenceBannerDates.ResolveAsync(database, [item], ct);
        return Ok(item);
    }

    [HttpGet("by-banner/{bannerId:guid}")]
    public async Task<IActionResult> GetByBanner(Guid bannerId, CancellationToken ct)
    {
        var item = await FindByBanner(bannerId, ct);
        return Ok(new { id = item?.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Create(ConferenceCreate input, CancellationToken ct, [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        if (!CanWrite) return StatusCode(403);
        if (string.IsNullOrWhiteSpace(input.Name) || input.BannerId == Guid.Empty ||
            kind != ConferenceKinds.Conference && input.BannerId.HasValue) return BadRequest();
        ConferenceBannerDates.Banner? banner = null;
        if (input.BannerId is { } bannerId)
        {
            if (await FindByBanner(bannerId, ct) is { } existing)
            {
                await ConferenceBannerDates.ResolveAsync(database, [existing], ct);
                return Ok(existing);
            }

            banner = await ConferenceBannerDates.FindAsync(database, bannerId, ct);
            if (banner is null) return Conflict("Исходная афиша больше недоступна.");
        }

        var item = ConferenceRules.Create(input.Name, input.EventDate ?? banner?.Start);
        item.Kind = kind;
        item.BannerId = input.BannerId;
        var moveBanner = banner is not null && item.EventDate != banner.Start;
        await using var transaction = moveBanner ? await database.Database.BeginTransactionAsync(ct) : null;
        database.Add(item);
        try
        {
            await database.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (input.BannerId.HasValue)
        {
            // A simultaneous request may have won the unique index.
            if (transaction is not null) await transaction.RollbackAsync(ct);
            if (await FindByBanner(input.BannerId.Value, ct) is { } created)
            {
                await ConferenceBannerDates.ResolveAsync(database, [created], ct);
                return Ok(created);
            }
            throw;
        }

        if (moveBanner && !await ConferenceBannerDates.MoveAsync(database, banner!, item.EventDate!.Value, ct))
            return Conflict("Афиша изменилась. Обновите страницу и повторите попытку.");

        if (transaction is not null) await transaction.CommitAsync(ct);
        return StatusCode(201, item);
    }

    private Task<ConferenceEntity?> FindByBanner(Guid bannerId, CancellationToken ct) =>
        database.Set<ConferenceEntity>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.BannerId == bannerId, ct);

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, ConferenceStatus input, CancellationToken ct, [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        if (!CanWrite) return StatusCode(403);
        var count = await database.Set<ConferenceEntity>().Where(item => item.Id == id && item.Kind == kind)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Archived, input.Archived), ct);
        return count == 0 ? NotFound() : NoContent();
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, ConferenceEdit input, CancellationToken ct, [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        if (!CanWrite) return StatusCode(403);
        if (string.IsNullOrWhiteSpace(input.Name)) return BadRequest();
        var name = input.Name.Trim();
        var date = input.EventDate;
        var hasEventDate = input.HasEventDate;
        var conferenceQuery = database.Set<ConferenceEntity>().Where(item => item.Id == id && item.Kind == kind);
        ConferenceBannerDates.Banner? banner = null;
        if (hasEventDate && await conferenceQuery.Where(item => !item.Archived)
                .Select(item => item.BannerId).SingleOrDefaultAsync(ct) is { } bannerId)
        {
            banner = await ConferenceBannerDates.FindAsync(database, bannerId, ct);
            if (banner is not null && !date.HasValue)
                return Conflict("У связанной афиши должна быть дата начала.");
        }

        var moveBanner = banner is not null && date != banner.Start;
        await using var transaction = moveBanner ? await database.Database.BeginTransactionAsync(ct) : null;
        var count = await conferenceQuery.Where(item => !item.Archived)
            .ExecuteUpdateAsync(update =>
            {
                update.SetProperty(item => item.Name, name);
                if (hasEventDate)
                    update.SetProperty(item => item.EventDate, date);
            }, ct);
        if (count == 0)
        {
            var conference = await conferenceQuery.AsNoTracking().SingleOrDefaultAsync(ct);
            if (conference is null) return NotFound();
            if (conference.Archived || conference.Name != name || hasEventDate && conference.EventDate != date)
                return Conflict("Конференция находится в архиве или её статус изменился. Обновите список.");
        }

        if (moveBanner && !await ConferenceBannerDates.MoveAsync(database, banner!, date!.Value, ct))
            return Conflict("Афиша изменилась. Обновите страницу и повторите попытку.");

        if (transaction is not null) await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct, [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        if (!CanWrite) return StatusCode(403);

        // The foreign key cascades to the papers. Older MySQL versions require DELETE without a table alias.
        var count = await database.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM pelican_conferences WHERE Id = {id} AND Kind = {kind} AND Archived = 0", ct);
        if (count != 0) return NoContent();

        return await database.Set<ConferenceEntity>().AnyAsync(item => item.Id == id && item.Kind == kind, ct)
            ? Conflict("Конференция находится в архиве или её статус изменился. Обновите список.")
            : NotFound();
    }

    [HttpGet("{id:guid}/papers")]
    public async Task<IActionResult> Papers(Guid id, CancellationToken ct)
    {
        if (!await database.Set<ConferenceEntity>().AnyAsync(item => item.Id == id, ct)) return NotFound();
        var papers = await PapersWithRefundTotal(database, id).ToListAsync(ct);
        return Ok(papers.Select(item => ToResponse(item.Paper, item.RefundTotal.HasValue, item.RefundTotal ?? 0m)));
    }

    [HttpGet("{id:guid}/participant-emails")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ParticipantEmails(Guid id, CancellationToken ct)
    {
        if (!await database.Set<ConferenceEntity>().AnyAsync(item => item.Id == id, ct)) return NotFound();

        var papers = await database.Set<ConferencePaper>().AsNoTracking()
            .Where(paper => paper.ConferenceId == id)
            .Select(paper => new { paper.AuthorId, paper.Details })
            .ToListAsync(ct);

        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var clientIds = new HashSet<Guid>();
        var emailFormat = new EmailAddressAttribute();

        foreach (var paper in papers)
        {
            var details = JsonSerializer.Deserialize<PaperDetails>(paper.Details, JsonOptions);
            if (details?.Coauthors is { } coauthors) clientIds.UnionWith(coauthors);

            var email = details?.Email?.Trim();
            if (email is { Length: > 0 } && emailFormat.IsValid(email))
                emails.Add(email);
            else
                clientIds.Add(paper.AuthorId);
        }

        foreach (var batch in clientIds.Chunk(500))
        {
            var clientEmails = await ConferenceRules.SelectParticipants(database.Set<ConsumerEntity>(), batch).AsNoTracking()
                .Select(client => client.Email)
                .ToListAsync(ct);
            foreach (var address in clientEmails)
            {
                var email = address?.Trim();
                if (email is { Length: > 0 } && emailFormat.IsValid(email))
                    emails.Add(email);
            }
        }

        var content = string.Join('\n', emails.Order(StringComparer.OrdinalIgnoreCase));
        return File(Encoding.UTF8.GetBytes(content), "text/plain; charset=utf-8", "conference-emails.txt");
    }

    [HttpGet("{id:guid}/mailing-labels")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MailingLabels(Guid id, CancellationToken ct)
    {
        if (!await database.Set<ConferenceEntity>().AnyAsync(item => item.Id == id, ct)) return NotFound();

        var papers = await database.Set<ConferencePaper>().AsNoTracking()
            .Where(paper => paper.ConferenceId == id)
            .Select(paper => new { paper.AuthorId, paper.Details })
            .ToListAsync(ct);
        var participantIds = new HashSet<Guid>();
        foreach (var paper in papers)
        {
            participantIds.Add(paper.AuthorId);
            var details = JsonSerializer.Deserialize<PaperDetails>(paper.Details, JsonOptions);
            if (details?.Coauthors is { } coauthors) participantIds.UnionWith(coauthors);
        }

        var labels = new List<ConferenceMailingLabel>();
        foreach (var batch in participantIds.Chunk(500))
        {
            var consumers = await ConferenceRules.SelectParticipants(database.Set<ConsumerEntity>(), batch)
                .AsNoTracking().ToListAsync(ct);
            labels.AddRange(consumers.Select(ConferenceMailingLabel.FromConsumer).OfType<ConferenceMailingLabel>());
        }

        if (labels.Count == 0) return NoContent();

        var ordered = labels.OrderBy(label => label.Recipient, StringComparer.Create(new CultureInfo("ru-RU"), true))
            .ThenBy(label => label.Address, StringComparer.Ordinal).ThenBy(label => label.PostalCode, StringComparer.Ordinal)
            .ToArray();
        return File(ConferenceMailingLabels.Create(ordered, ct), PaperReceiptWord.ContentType, "Почтовые наклейки.docx");
    }

    internal static IQueryable<PaperWithRefundTotal> PapersWithRefundTotal(PelicanDataDbContext database, Guid id) =>
        database.Set<ConferencePaper>().AsNoTracking()
            .Where(item => item.ConferenceId == id).OrderByDescending(item => item.ReceivedAt)
            .Select(paper => new PaperWithRefundTotal(
                paper,
                // An absent group yields null; a group with only unspecified amounts yields zero.
                database.Set<ConferenceRefund>().Where(refund => refund.PaperId == paper.Id)
                    .GroupBy(refund => refund.PaperId)
                    .Select(group => (decimal?)group.Sum(refund => refund.Amount ?? 0m))
                    .FirstOrDefault()));

    internal sealed record PaperWithRefundTotal(ConferencePaper Paper, decimal? RefundTotal);

    [HttpPost("{id:guid}/papers")]
    public Task<IActionResult> CreatePaper(Guid id, PaperInput input, CancellationToken ct) =>
        SavePaper(id, null, input, ct);

    [HttpPut("{id:guid}/papers/{paperId:guid}")]
    public Task<IActionResult> UpdatePaper(Guid id, Guid paperId, PaperInput input, CancellationToken ct) =>
        SavePaper(id, paperId, input, ct);

    [HttpPost("{id:guid}/papers/{paperId:guid}/payment")]
    public Task<IActionResult> MarkPaid(Guid id, Guid paperId, CancellationToken ct) =>
        ChangePayment(id, paperId, paid: true, ct);

    [HttpDelete("{id:guid}/papers/{paperId:guid}/payment")]
    public Task<IActionResult> CancelPayment(Guid id, Guid paperId, CancellationToken ct) =>
        ChangePayment(id, paperId, paid: false, ct);

    private async Task<IActionResult> ChangePayment(Guid id, Guid paperId, bool paid, CancellationToken ct)
    {
        if (!CanWrite) return StatusCode(403);

        await using var transaction = await database.Database.BeginTransactionAsync(ct);
        var conference = await LockConference(database, id, ct);
        if (conference is null) return NotFound();
        if (!ConferenceRules.CanEditPapers(conference)) return Conflict("Конференция находится в архиве.");

        var paper = await database.Set<ConferencePaper>()
            .SingleOrDefaultAsync(item => item.Id == paperId && item.ConferenceId == id, ct);
        if (paper is null) return NotFound();

        if (!paid)
        {
            paper.PaidAt = null;
            // Older MySQL versions require DELETE without a table alias.
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM pelican_conferences_refunds WHERE PaperId = {paperId}", ct);
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM pelican_payment_notifications WHERE PaperId = {paperId} AND RefundId = {Guid.Empty}", ct);
            await database.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(new PaperPayment(null));
        }

        if (paper.PaidAt is not null) return Ok(new PaperPayment(PaymentDate(paper)));

        var template = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.PaymentNotificationId)
            .Select(item => item.Operations).SingleOrDefaultAsync(ct);
        if (template is null) return UnprocessableEntity("Шаблон уведомления об оплате пуст.");
        var email = EmailTemplateContent.Read(template);
        var recipient = (await database.Set<ConsumerEntity>().AsNoTracking()
            .Where(author => author.Id == paper.AuthorId).Select(author => author.Email)
            .SingleOrDefaultAsync(ct))?.Trim();
        if (string.IsNullOrEmpty(recipient) || !EmailSettings.IsMailbox(recipient))
            return UnprocessableEntity("В карточке автора нет корректного e-mail.");

        var now = DateTime.UtcNow;
        paper.PaidAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
        var fields = await PaperReceiptFields.Resolve(database, paper, conference.Name,
            email.UsesField("coauthors"), ct);
        var rendered = email.MapOperations(ops => PaperReceiptContent.Render(ops, fields));
        if (!PaperReceiptEmail.HasContent(rendered.Operations))
            return UnprocessableEntity("Письмо по шаблону уведомления об оплате пусто.");

        database.Add(new PaymentNotification
        {
            Id = Guid.NewGuid(),
            PaperId = paperId,
            Recipient = recipient,
            Operations = rendered.Write(),
            AvailableAt = now
        });
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new PaperPayment(PaymentDate(paper), NotificationQueued: true));
    }

    [HttpDelete("{id:guid}/papers/{paperId:guid}")]
    public async Task<IActionResult> DeletePaper(Guid id, Guid paperId, CancellationToken ct)
    {
        if (!CanWrite) return StatusCode(403);

        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var conference = await LockConference(database, id, ct);
        if (conference is null) return NotFound();
        if (!ConferenceRules.CanEditPapers(conference)) return Conflict("Конференция находится в архиве.");

        var deleted = await ConferencePaperStorage.DeleteAsync(database, id, paperId, ct);
        await transaction.CommitAsync(ct);
        return deleted == 0 ? NotFound() : NoContent();
    }

    private async Task<IActionResult> SavePaper(Guid id, Guid? paperId, PaperInput input, CancellationToken ct)
    {
        if (!CanWrite) return StatusCode(403);
        var incomingNumber = input.IncomingNumber?.Trim();
        var email = input.Email?.Trim();
        if (email is { Length: > 0 } && !new EmailAddressAttribute().IsValid(email))
            return BadRequest("Укажите корректный Email автора.");
        if ((paperId.HasValue && string.IsNullOrEmpty(incomingNumber)) || string.IsNullOrWhiteSpace(input.Title)
            || !ConferenceRules.HasValidParticipants(input.AuthorId, input.Coauthors)
            || input.Costs.Values.Any(value => value is < 0 or > 1_000_000_000)
            || input.Costs.Keys.Any(key => !ConferencePricing.Fields.Contains(key)))
            return BadRequest("Проверьте поля доклада, участников и стоимости.");

        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Lock the parent before checking its status so archiving and paper writes serialize.
        var conference = await LockConference(database, id, ct);
        if (conference is null) return NotFound();
        if (!ConferenceRules.CanEditPapers(conference)) return Conflict("Конференция находится в архиве.");

        var paper = paperId.HasValue
            ? await database.Set<ConferencePaper>().SingleOrDefaultAsync(item => item.Id == paperId && item.ConferenceId == id, ct)
            : new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = id };
        if (paper is null) return NotFound();

        var participants = input.Coauthors.Append(input.AuthorId).ToArray();
        var cards = await ConferenceRules.SelectParticipants(database.Set<ConsumerEntity>(), participants)
            .AsNoTracking().Include(card => card.Phones).ToListAsync(ct);
        if (cards.Count != participants.Length) return BadRequest("Участник отсутствует в справочнике.");

        var author = cards.Single(card => card.Id == input.AuthorId);
        var authorChanged = paper.AuthorId != input.AuthorId;
        if (authorChanged)
        {
            paper.AuthorId = input.AuthorId;
            paper.AuthorName = string.Join(" ", new[] { author.LastName, author.FirstName, author.Patronymic }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        var processorId = (Guid)HttpContext.Items["UserId"]!;
        if (!paperId.HasValue)
        {
            var processor = await database.Users.SingleAsync(item => item.Id == processorId, ct);
            paper.ProcessorId = processorId;
            paper.ProcessorName = processor.LastName + " " + Initial(processor.Name) + Initial(processor.Patronymic);
            database.Add(paper);
        }

        if (string.IsNullOrEmpty(incomingNumber))
        {
            var numbers = await database.Set<ConferencePaper>().Where(item => item.ConferenceId == id)
                .Select(item => item.IncomingNumber).ToListAsync(ct);
            incomingNumber = ConferenceRules.NextIncomingNumber(numbers);
            if (incomingNumber.Length > 150) return Conflict("Не удалось назначить следующий входящий номер.");
        }

        paper.IncomingNumber = incomingNumber;
        paper.ReceivedAt = ConferenceRules.ReceivedAt(input.ReceivedAt, paperId.HasValue ? paper.ReceivedAt : null, DateTime.UtcNow);
        var phone = input.Phone ?? author.Phones.OrderBy(item => item.Id).ElementAtOrDefault(author.PrimaryPhoneIndex)?.Number ?? "";
        email ??= !paperId.HasValue || authorChanged
            ? author.Email
            : JsonSerializer.Deserialize<PaperDetails>(paper.Details, JsonOptions)?.Email;
        paper.Details = JsonSerializer.Serialize(new PaperDetails(input.Title.Trim(), input.Section, input.Pages, phone,
            input.Coauthors, input.Costs, input.NoPrintedCopy, email), JsonOptions);
        var refunds = database.Set<ConferenceRefund>().Where(refund => refund.PaperId == paper.Id);
        var hasPartialRefund = paperId.HasValue && await refunds.AnyAsync(ct);
        var refundTotal = hasPartialRefund ? await refunds.SumAsync(refund => refund.Amount, ct) ?? 0m : 0m;
        try
        {
            await database.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is MySqlException { Number: 1062 })
        {
            return Conflict("Входящий номер уже используется в этой конференции.");
        }
        return Ok(ToResponse(paper, hasPartialRefund, refundTotal));
    }

    private static object ToResponse(ConferencePaper paper, bool hasPartialRefund, decimal refundTotal)
    {
        var details = JsonSerializer.Deserialize<PaperDetails>(paper.Details, JsonOptions)!;
        var pricing = ConferencePricing.Calculate(details.Costs, details.Pages);
        return new
        {
            paper.Id, paper.IncomingNumber, paper.AuthorId, paper.AuthorName, paper.ProcessorName,
            ReceivedAt = DateTime.SpecifyKind(paper.ReceivedAt, DateTimeKind.Utc),
            PaidAt = PaymentDate(paper),
            HasPartialRefund = hasPartialRefund,
            RefundsExceedTotal = hasPartialRefund && refundTotal > pricing.Total,
            Details = details with { Costs = details.Costs.Where(entry => ConferencePricing.Fields.Contains(entry.Key)).ToDictionary() },
            Pricing = pricing
        };
    }

    internal static async Task<ConferenceEntity?> LockConference(PelicanDataDbContext database, Guid id, CancellationToken ct)
    {
        var conferences = database.Set<ConferenceEntity>();
        if (database.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            return await conferences.SingleOrDefaultAsync(item => item.Id == id, ct);

        var locked = await conferences
            .FromSqlInterpolated($"SELECT * FROM pelican_conferences WHERE Id = {id} FOR UPDATE").ToListAsync(ct);
        return locked.SingleOrDefault();
    }

    private static DateTime? PaymentDate(ConferencePaper paper) =>
        paper.PaidAt is { } date ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : null;

    private static string Initial(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim()[0] + ".";
}

public sealed record ConferenceEdit([Required, StringLength(255)] string Name)
{
    private DateOnly? eventDate;

    public DateOnly? EventDate
    {
        get => eventDate;
        init
        {
            eventDate = value;
            HasEventDate = true;
        }
    }

    internal bool HasEventDate { get; private set; }
}
public sealed record ConferenceCreate([Required, StringLength(255)] string Name, DateOnly? EventDate, Guid? BannerId = null);
public sealed record ConferenceStatus(bool Archived);
public sealed record PaperPayment(DateTime? PaidAt, bool NotificationQueued = false);
public sealed record PaperInput(
    [StringLength(150)] string? IncomingNumber, Guid AuthorId, [Required, MaxLength(1000)] Guid[] Coauthors,
    [Required, StringLength(500)] string Title, [StringLength(255)] string? Section, [Range(1, int.MaxValue)] int Pages,
    [StringLength(64)] string? Phone, DateTimeOffset? ReceivedAt,
    [Required] Dictionary<string, decimal> Costs, bool NoPrintedCopy, [StringLength(255)] string? Email = null);
public sealed record PaperDetails(string Title, string? Section, int Pages, string Phone, Guid[] Coauthors,
    Dictionary<string, decimal> Costs, bool NoPrintedCopy, string? Email = null);

public static class ConferencePricing
{
    public static IReadOnlyList<string> Fields { get; } =
        ["payment2", "certificate", "diploma", "shipping", "program", "digital", "contest", "coauthorParticipation", "medal", "agreement", "sms"];

    public static ConferenceAmounts Calculate(IReadOnlyDictionary<string, decimal> costs, int pages)
    {
        var pageCost = costs.GetValueOrDefault("payment2") * pages;
        var services = Fields.Skip(1).Sum(key => costs.GetValueOrDefault(key));
        return new(pageCost, Math.Round(pageCost + services, 2, MidpointRounding.AwayFromZero));
    }
}

public sealed record ConferenceAmounts(decimal PageCost, decimal Total);

public static class ConferenceRules
{
    public static string NextIncomingNumber(IEnumerable<string> incomingNumbers)
    {
        var maximum = BigInteger.Zero;
        foreach (var incomingNumber in incomingNumbers)
        {
            if (incomingNumber.All(char.IsAsciiDigit)
                && BigInteger.TryParse(incomingNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                maximum = BigInteger.Max(maximum, number);
        }

        return (maximum + BigInteger.One).ToString(CultureInfo.InvariantCulture);
    }

    public static IQueryable<ConsumerEntity> SelectParticipants(IQueryable<ConsumerEntity> consumers, Guid[] participants)
    {
        // Use scalar GUID parameters: the MySQL provider loses type mappings for GUID collections.
        Expression<Func<ConsumerEntity, bool>> predicate = card => false;
        foreach (var participant in participants)
        {
            Expression<Func<ConsumerEntity, bool>> matches = card => card.Id == participant;
            predicate = Expression.Lambda<Func<ConsumerEntity, bool>>(
                Expression.OrElse(predicate.Body, Expression.Invoke(matches, predicate.Parameters[0])),
                predicate.Parameters);
        }
        return consumers.Where(predicate);
    }

    public static ConferenceEntity Create(string name, DateOnly? eventDate = null) =>
        new() { Id = Guid.NewGuid(), Name = name.Trim(), EventDate = eventDate };

    public static bool CanEditPapers(ConferenceEntity conference) => !conference.Archived;

    public static bool HasValidParticipants(Guid author, Guid[] coauthors) =>
        author != Guid.Empty && !coauthors.Contains(Guid.Empty) && !coauthors.Contains(author)
        && coauthors.Length == coauthors.Distinct().Count();

    public static DateTime ReceivedAt(DateTimeOffset? submitted, DateTime? stored, DateTime utcNow) =>
        submitted?.UtcDateTime ?? stored ?? utcNow;
}
