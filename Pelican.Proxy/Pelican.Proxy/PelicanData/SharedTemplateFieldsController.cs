using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace Pelican.Proxy.PelicanData;

public sealed class SharedTemplateField
{
    public Guid Id { get; set; }
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string Key { get; set; } = "";
    internal string LegacyKey => Id.ToString("N");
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
        if (id.HasValue)
        {
            await database.SaveChangesAsync(ct);
            return Ok(field);
        }

        var assigned = (await database.Set<SharedTemplateField>().Select(item => item.Key).ToListAsync(ct)).ToHashSet();
        database.Add(field);
        for (var number = 1; number <= 9999; number++)
        {
            var key = number.ToString("D4", CultureInfo.InvariantCulture);
            if (assigned.Contains(key)) continue;

            field.Key = key;
            try
            {
                await database.SaveChangesAsync(ct);
                return Ok(field);
            }
            catch (DbUpdateException error) when (error.InnerException is MySqlException { Number: 1062 })
            {
                // Another request may have reserved this candidate after the initial read.
            }
        }

        return Conflict(new { message = "Свободных технических ключей для полей справочника нет." });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var field = await database.Set<SharedTemplateField>().FindAsync([id], ct);
        if (field is null) return NotFound();
        var template = await database.Set<PaperReceiptTemplate>().AsNoTracking().SingleAsync(t => t.Id == PaperReceiptTemplate.SharedId, ct);
        bool UsesField(string operations)
        {
            var parsed = PaperReceiptContent.ReadTemplate(operations);
            return PaperReceiptContent.UsesField(parsed, field.Key) ||
                PaperReceiptContent.UsesField(parsed, field.LegacyKey);
        }

        bool EmailUsesField(string operations)
        {
            var email = EmailTemplateContent.Read(operations);
            return email.UsesField(field.Key) || email.UsesField(field.LegacyKey);
        }

        var uses = new List<string>();
        if (EmailUsesField(template.Operations))
            uses.Add("Сопроводительное письмо или его вложения");
        if (UsesField(template.DocumentOperations ?? "[]"))
            uses.Add("Документ (PDF)");
        if (uses.Count > 0)
            return Conflict(new { message = $"Поле используется в шаблонах «Прием доклада» — {string.Join(", ", uses)}. Сначала удалите его из указанных шаблонов." });
        var paymentOperations = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.PaymentNotificationId)
            .Select(item => item.Operations)
            .SingleOrDefaultAsync(ct);
        if (paymentOperations is not null &&
            EmailUsesField(paymentOperations))
            return Conflict(new { message = "Поле используется в шаблоне «Уведомление об оплате». Сначала удалите его из шаблона." });
        var certificateOperations = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.CertificateId)
            .Select(item => item.DocumentOperations)
            .SingleOrDefaultAsync(ct);
        if (certificateOperations is not null &&
            UsesField(certificateOperations))
            return Conflict(new { message = "Поле используется в шаблоне «Справка». Сначала удалите его из шаблона." });
        var agreementOperations = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.AgreementId)
            .Select(item => item.DocumentOperations)
            .SingleOrDefaultAsync(ct);
        if (agreementOperations is not null && UsesField(agreementOperations))
            return Conflict(new { message = "Поле используется в шаблоне «Договор». Сначала удалите его из шаблона." });
        var firstEditionTemplateId = PaperReceiptTemplate.ScopedId(PaperReceiptTemplate.SharedId, ConferenceKinds.ElectronicEdition);
        var lastEditionTemplateId = PaperReceiptTemplate.ScopedId(PaperReceiptTemplate.RefundNotificationId, ConferenceKinds.ElectronicEdition);
        var editionTemplates = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id >= firstEditionTemplateId && item.Id <= lastEditionTemplateId).ToListAsync(ct);
        if (editionTemplates.Any(item => EmailUsesField(item.Operations) ||
            item.DocumentOperations is { } document && UsesField(document)))
            return Conflict(new { message = "Поле используется в шаблонах электронных изданий. Сначала удалите его из шаблона." });
        database.Remove(field);
        await database.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }
}
