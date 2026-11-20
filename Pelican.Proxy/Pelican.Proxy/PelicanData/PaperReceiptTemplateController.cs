using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data/conferences/templates/paper-receipt")]
public sealed class PaperReceiptTemplateController(PelicanDataDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);

        var operations = await database.Set<PaperReceiptTemplate>()
            .Where(template => template.Id == PaperReceiptTemplate.SharedId)
            .Select(template => template.Operations)
            .SingleAsync(cancellationToken);
        return Ok(new PaperReceiptTemplateDocument(JsonSerializer.Deserialize<JsonElement>(operations)));
    }

    [HttpPut]
    [RequestSizeLimit(256 * 1024)]
    public async Task<IActionResult> Save(PaperReceiptTemplateDocument document, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (document.Operations.ValueKind != JsonValueKind.Array ||
            !document.Operations.EnumerateArray().All(IsTextOperation))
        {
            return BadRequest("Шаблон должен содержать текст и атрибуты форматирования.");
        }

        var template = await database.Set<PaperReceiptTemplate>()
            .SingleAsync(item => item.Id == PaperReceiptTemplate.SharedId, cancellationToken);
        template.Operations = document.Operations.GetRawText();
        await database.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static bool IsTextOperation(JsonElement operation) =>
        operation.ValueKind == JsonValueKind.Object &&
        operation.TryGetProperty("insert", out var insert) &&
        insert.ValueKind == JsonValueKind.String &&
        operation.EnumerateObject().All(property =>
            property.NameEquals("insert") ||
            (property.NameEquals("attributes") && property.Value.ValueKind == JsonValueKind.Object));
}

public sealed record PaperReceiptTemplateDocument(JsonElement Operations);
