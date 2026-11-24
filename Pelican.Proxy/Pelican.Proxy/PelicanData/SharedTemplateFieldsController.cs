using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

public sealed class SharedTemplateField
{
    public Guid Id { get; set; }
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string Key => Id.ToString("N");
}

public sealed record SharedFieldInput([Required, MaxLength(160)] string Label, [Required, MaxLength(4096)] string Value);

[ApiController]
[Route("api/pelican-data/conferences/template-fields")]
public sealed class SharedTemplateFieldsController(PelicanDataDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        return Ok(await database.Set<SharedTemplateField>().AsNoTracking().OrderBy(f => f.Label).ToListAsync(ct));
    }

    [HttpPost]
    public Task<IActionResult> Create(SharedFieldInput input, CancellationToken ct) => Save(null, input, ct);

    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, SharedFieldInput input, CancellationToken ct) => Save(id, input, ct);

    private async Task<IActionResult> Save(Guid? id, SharedFieldInput input, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        var field = id.HasValue ? await database.Set<SharedTemplateField>().FindAsync([id.Value], ct)
            : new SharedTemplateField { Id = Guid.NewGuid() };
        if (field is null) return NotFound();
        field.Label = input.Label.Trim();
        field.Value = input.Value;
        if (!id.HasValue) database.Add(field);
        await database.SaveChangesAsync(ct);
        return Ok(field);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var field = await database.Set<SharedTemplateField>().FindAsync([id], ct);
        if (field is null) return NotFound();
        var template = await database.Set<PaperReceiptTemplate>().AsNoTracking().SingleAsync(t => t.Id == PaperReceiptTemplate.SharedId, ct);
        var uses = new List<string>();
        if (PaperReceiptContent.UsesField(JsonSerializer.Deserialize<JsonElement>(template.Operations), field.Key))
            uses.Add("Сопроводительное письмо");
        if (PaperReceiptContent.UsesField(JsonSerializer.Deserialize<JsonElement>(template.DocumentOperations ?? "[]"), field.Key))
            uses.Add("Документ (PDF)");
        if (uses.Count > 0)
            return Conflict(new { message = $"Поле используется в шаблонах «Прием доклада» — {string.Join(", ", uses)}. Сначала удалите его из указанных шаблонов." });
        var paymentOperations = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.PaymentNotificationId)
            .Select(item => item.Operations)
            .SingleOrDefaultAsync(ct);
        if (paymentOperations is not null &&
            PaperReceiptContent.UsesField(JsonSerializer.Deserialize<JsonElement>(paymentOperations), field.Key))
            return Conflict(new { message = "Поле используется в шаблоне «Уведомление об оплате». Сначала удалите его из шаблона." });
        var certificateOperations = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.CertificateId)
            .Select(item => item.DocumentOperations)
            .SingleOrDefaultAsync(ct);
        if (certificateOperations is not null &&
            PaperReceiptContent.UsesField(JsonSerializer.Deserialize<JsonElement>(certificateOperations), field.Key))
            return Conflict(new { message = "Поле используется в шаблоне «Справка». Сначала удалите его из шаблона." });
        database.Remove(field);
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }
}
