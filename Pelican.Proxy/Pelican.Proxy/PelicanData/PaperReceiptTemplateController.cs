using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
        var source = await (from paper in database.Set<ConferencePaper>().AsNoTracking()
                            join conference in database.Set<ConferenceEntity>().AsNoTracking()
                                on paper.ConferenceId equals conference.Id
                            where conference.Id == id && paper.Id == paperId
                            select new { Paper = paper, Conference = conference.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (source is null) return NotFound();

        var operations = await LoadOperations(cancellationToken);
        var fields = await PaperReceiptFields.Resolve(database, source.Paper, source.Conference,
            PaperReceiptContent.UsesField(operations, "coauthors"), cancellationToken);
        return Ok(new PaperReceiptTemplateDocument(PaperReceiptContent.Render(operations, fields)));
    }

    private async Task<JsonElement> LoadOperations(CancellationToken cancellationToken)
    {
        var operations = await database.Set<PaperReceiptTemplate>()
            .Where(template => template.Id == PaperReceiptTemplate.SharedId)
            .Select(template => template.Operations)
            .SingleAsync(cancellationToken);
        return JsonSerializer.Deserialize<JsonElement>(operations);
    }
}

public sealed record PaperReceiptTemplateDocument(JsonElement Operations,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PaperReceiptField>? Fields = null);
