using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Email;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data/conferences")]
public sealed class PaperReceiptTemplateController(PelicanDataDbContext database) : ControllerBase
{
    [HttpGet("templates/paper-receipt")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);

        var operations = await LoadOperations(cancellationToken);
        return Ok(new PaperReceiptTemplateDocument(operations, PaperReceiptFields.Catalog));
    }

    [HttpPut("templates/paper-receipt")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Save(PaperReceiptTemplateDocument document, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (document.Operations.ValueKind != JsonValueKind.Array ||
            !document.Operations.EnumerateArray().All(PaperReceiptContent.IsSupportedOperation))
        {
            return BadRequest("Шаблон содержит неизвестное поле или неподдерживаемый элемент.");
        }

        var template = await database.Set<PaperReceiptTemplate>()
            .SingleAsync(item => item.Id == PaperReceiptTemplate.SharedId, cancellationToken);
        template.Operations = document.Operations.GetRawText();
        await database.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/papers/{paperId:guid}/receipt")]
    public async Task<IActionResult> Generate(Guid id, Guid paperId, CancellationToken cancellationToken)
    {
        var receipt = await PrepareReceipt(id, paperId, cancellationToken);
        return receipt is null
            ? NotFound()
            : Ok(new PaperReceiptTemplateDocument(receipt.Operations, Revision: receipt.Revision));
    }

    [HttpPost("{id:guid}/papers/{paperId:guid}/receipt/send")]
    [RequestSizeLimit(4 * 1024)]
    public async Task<IActionResult> Send(Guid id, Guid paperId, PaperReceiptSendRequest request,
        [FromServices] IEmailSender sender, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);

        var receipt = await PrepareReceipt(id, paperId, cancellationToken);
        if (receipt is null) return NotFound();
        if (request.Revision != receipt.Revision)
            return Conflict(new { message = "Данные изменились. Закройте окно и откройте предпросмотр заново." });
        if (!PaperReceiptEmail.HasContent(receipt.Operations))
            return UnprocessableEntity(new { message = "Сформированный документ пуст." });

        var recipient = await database.Set<ConsumerEntity>().AsNoTracking()
            .Where(author => author.Id == receipt.AuthorId)
            .Select(author => author.Email)
            .SingleOrDefaultAsync(cancellationToken);
        recipient = recipient?.Trim();
        if (string.IsNullOrEmpty(recipient) || !EmailSettings.IsMailbox(recipient))
            return UnprocessableEntity(new { message = "В карточке автора нет корректного e-mail." });

        try
        {
            await sender.SendAsync(recipient, "Прием доклада", PaperReceiptEmail.CreateBody(receipt.Operations),
                cancellationToken);
            return NoContent();
        }
        catch (EmailDeliveryException error)
        {
            return UnprocessableEntity(new { message = error.Message });
        }
    }

    private async Task<PreparedReceipt?> PrepareReceipt(Guid id, Guid paperId, CancellationToken cancellationToken)
    {
        var source = await (from paper in database.Set<ConferencePaper>().AsNoTracking()
                            join conference in database.Set<ConferenceEntity>().AsNoTracking()
                                on paper.ConferenceId equals conference.Id
                            where conference.Id == id && paper.Id == paperId
                            select new { Paper = paper, Conference = conference.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (source is null) return null;

        var operations = await LoadOperations(cancellationToken);
        var fields = await PaperReceiptFields.Resolve(database, source.Paper, source.Conference,
            PaperReceiptContent.UsesField(operations, "coauthors"), cancellationToken);
        var rendered = PaperReceiptContent.Render(operations, fields);
        var revisionInput = $"{id:N}{paperId:N}{source.Paper.AuthorId:N}{rendered.GetRawText()}";
        var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(revisionInput)));
        return new PreparedReceipt(source.Paper.AuthorId, rendered, revision);
    }

    private async Task<JsonElement> LoadOperations(CancellationToken cancellationToken)
    {
        var operations = await database.Set<PaperReceiptTemplate>()
            .Where(template => template.Id == PaperReceiptTemplate.SharedId)
            .Select(template => template.Operations)
            .SingleAsync(cancellationToken);
        return JsonSerializer.Deserialize<JsonElement>(operations);
    }

    private sealed record PreparedReceipt(Guid AuthorId, JsonElement Operations, string Revision);
}

public sealed record PaperReceiptTemplateDocument(JsonElement Operations,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PaperReceiptField>? Fields = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Revision = null);

public sealed record PaperReceiptSendRequest([Required, StringLength(64, MinimumLength = 64)] string Revision);
