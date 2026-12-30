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
    private const int TemplateSizeLimit = 2 * 1024 * 1024;

    [HttpGet("templates/paper-receipt")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();

        var template = await LoadTemplate(kind, cancellationToken);
        var (fields, aliases) = await LoadCatalog(cancellationToken);
        var email = EmailTemplateContent.Read(template.Operations).MapOperations(ops => PaperReceiptContent.WithSharedFieldKeys(ops, aliases));
        return Ok(new PaperReceiptTemplateDocument(email.Operations, fields, Attachments: email.Attachments,
            LegacyDocumentRemoved: email.LegacyDocumentRemoved ? true : null,
            DocumentOperations: PaperReceiptContent.WithSharedFieldKeys(ParseOperations(template.DocumentOperations ?? "[]"), aliases)));
    }

    [HttpGet("templates/payment-notification")]
    public async Task<IActionResult> GetPaymentNotification(CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();

        var template = await PaperReceiptTemplate.LoadAsync(database, PaperReceiptTemplate.PaymentNotificationId, kind, cancellationToken);
        var (fields, aliases) = await LoadCatalog(cancellationToken);
        var email = EmailTemplateContent.Read(template?.Operations ?? "[]").MapOperations(ops => PaperReceiptContent.WithSharedFieldKeys(ops, aliases));
        return Ok(new PaperReceiptTemplateDocument(email.Operations, fields, Attachments: email.Attachments));
    }

    [HttpGet("templates/refund-notification")]
    public async Task<IActionResult> GetRefundNotification(CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();

        var (fields, aliases) = await LoadCatalog(cancellationToken);
        var template = await RefundNotificationContent.LoadAsync(database, cancellationToken, kind);
        var email = template.MapOperations(ops => PaperReceiptContent.WithSharedFieldKeys(ops, aliases));
        return Ok(new PaperReceiptTemplateDocument(email.Operations,
            fields.Concat(RefundNotificationContent.Fields).ToArray(), Attachments: email.Attachments));
    }

    [HttpGet("templates/certificate")]
    public async Task<IActionResult> GetCertificate(CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();

        var (fields, aliases) = await LoadCatalog(cancellationToken);
        return Ok(new PaperReceiptTemplateDocument(ParseOperations("[]"),
            fields.Concat(CertificateContent.Fields).ToArray(),
            DocumentOperations: PaperReceiptContent.WithSharedFieldKeys(await LoadCertificate(kind, cancellationToken), aliases)));
    }

    [HttpGet("templates/agreement")]
    public async Task<IActionResult> GetAgreement(CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();

        var (fields, aliases) = await LoadCatalog(cancellationToken);
        var operations = await LoadDocument(PaperReceiptTemplate.AgreementId, kind, cancellationToken);
        return Ok(new PaperReceiptTemplateDocument(ParseOperations("[]"), fields.Concat(AgreementContent.Fields).ToArray(),
            DocumentOperations: PaperReceiptContent.WithSharedFieldKeys(ParseOperations(operations ?? "[]"), aliases)));
    }

    private async Task<JsonElement> LoadCertificate(string kind, CancellationToken cancellationToken)
    {
        var operations = await LoadDocument(PaperReceiptTemplate.CertificateId, kind, cancellationToken);
        return operations is null ? DefaultCertificateTemplate.Operations : ParseOperations(operations);
    }

    private async Task<string?> LoadDocument(int templateId, string kind, CancellationToken cancellationToken) =>
        (await PaperReceiptTemplate.LoadAsync(database, templateId, kind, cancellationToken))?.DocumentOperations;

    private async Task<(IReadOnlyList<PaperReceiptField> Fields, IReadOnlyDictionary<string, string> Aliases)> LoadCatalog(
        CancellationToken cancellationToken)
    {
        var shared = await database.Set<SharedTemplateField>().AsNoTracking().OrderBy(f => f.Label).ToListAsync(cancellationToken);
        var fields = PaperReceiptFields.Catalog
            .Concat(shared.Select(field => new PaperReceiptField(field.Key, field.Label, PaperReceiptFields.Shared)))
            .ToArray();
        return (fields, shared.ToDictionary(field => field.LegacyKey, field => field.Key));
    }

    [HttpPut("templates/paper-receipt")]
    [RequestSizeLimit(2 * TemplateSizeLimit + EmailTemplateContent.AttachmentSizeLimit + 1024)]
    public Task<IActionResult> Save(PaperReceiptTemplateDocument document, CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference) =>
        SaveTemplate(document, PaperReceiptTemplate.SharedId, kind, cancellationToken);

    [HttpPut("templates/payment-notification")]
    [RequestSizeLimit(TemplateSizeLimit + EmailTemplateContent.AttachmentSizeLimit + 1024)]
    public Task<IActionResult> SavePaymentNotification(PaperReceiptTemplateDocument document, CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference) =>
        SaveTemplate(document, PaperReceiptTemplate.PaymentNotificationId, kind, cancellationToken);

    [HttpPut("templates/refund-notification")]
    [RequestSizeLimit(TemplateSizeLimit + EmailTemplateContent.AttachmentSizeLimit + 1024)]
    public Task<IActionResult> SaveRefundNotification(PaperReceiptTemplateDocument document, CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference) =>
        SaveTemplate(document, PaperReceiptTemplate.RefundNotificationId, kind, cancellationToken);

    [HttpPut("templates/certificate")]
    [RequestSizeLimit(TemplateSizeLimit + 1024)]
    public Task<IActionResult> SaveCertificate(PaperReceiptTemplateDocument document, CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference) =>
        SaveTemplate(document, PaperReceiptTemplate.CertificateId, kind, cancellationToken);

    [HttpPut("templates/agreement")]
    [RequestSizeLimit(TemplateSizeLimit + 1024)]
    public Task<IActionResult> SaveAgreement(PaperReceiptTemplateDocument document, CancellationToken cancellationToken,
        [FromQuery] string kind = ConferenceKinds.Conference) =>
        SaveTemplate(document, PaperReceiptTemplate.AgreementId, kind, cancellationToken);

    private async Task<IActionResult> SaveTemplate(PaperReceiptTemplateDocument document, int templateId, string kind,
        CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);
        if (!ConferenceKinds.IsSupported(kind)) return BadRequest();
        var letter = document.Operations;
        var pdf = document.DocumentOperations;
        var attachments = document.Attachments;
        var isCertificate = templateId == PaperReceiptTemplate.CertificateId;
        var isAgreement = templateId == PaperReceiptTemplate.AgreementId;
        var isRefund = templateId == PaperReceiptTemplate.RefundNotificationId;
        if (isRefund && pdf is not null)
            return BadRequest("Шаблон уведомления о возврате содержит только письмо.");
        if (templateId == PaperReceiptTemplate.PaymentNotificationId && pdf is not null)
            return BadRequest("Шаблон уведомления об оплате содержит только письмо.");
        if (templateId == PaperReceiptTemplate.CertificateId && letter.ValueKind != JsonValueKind.Undefined)
            return BadRequest("Шаблон справки содержит только документ.");
        if (isAgreement && letter.ValueKind != JsonValueKind.Undefined)
            return BadRequest("Шаблон договора содержит только документ.");
        if (document.LegacyDocumentRemoved is not null && templateId != PaperReceiptTemplate.SharedId)
            return BadRequest("В этом шаблоне нет отдельного документа.");
        if (attachments is not null && ((isCertificate || isAgreement) ||
            EmailTemplateContent.AttachmentSize(attachments) > EmailTemplateContent.AttachmentSizeLimit ||
            attachments.Any(attachment => !IsValidAttachment(attachment, isRefund))))
            return BadRequest("Проверьте имена, содержимое и размер вложений.");
        if ((letter.ValueKind == JsonValueKind.Undefined && pdf is null && attachments is null && document.LegacyDocumentRemoved is null) ||
            (letter.ValueKind != JsonValueKind.Undefined && !IsValidTemplate(letter, allowPageBreaks: false, refund: isRefund)) ||
            (pdf is { } operations && !IsValidTemplate(operations, allowPageBreaks: true, certificate: isCertificate, agreement: isAgreement)))
        {
            return BadRequest("Шаблон содержит неизвестное поле или неподдерживаемый элемент.");
        }

        await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var shared = await database.Set<SharedTemplateField>().AsNoTracking().ToListAsync(cancellationToken);
        var keys = shared.SelectMany(field => new[] { field.Key, field.LegacyKey }).ToHashSet();
        if ((letter.ValueKind != JsonValueKind.Undefined && !IsValidTemplate(letter, false, keys, refund: isRefund)) ||
            (pdf is { } doc && !IsValidTemplate(doc, true, keys, isCertificate, isAgreement)) ||
            attachments?.Any(attachment => attachment.Operations is { } ops && !IsValidTemplate(ops, true, keys, refund: isRefund)) == true)
            return BadRequest("Одно из полей удалено из справочника. Обновите шаблон.");
        var scopedId = PaperReceiptTemplate.ScopedId(templateId, kind);
        var template = await database.Set<PaperReceiptTemplate>().FindAsync([scopedId], cancellationToken);
        if (template is null)
        {
            var fallback = await PaperReceiptTemplate.LoadAsync(database, templateId, kind, cancellationToken);
            if (templateId == PaperReceiptTemplate.SharedId && fallback is null) return NotFound();

            template = new PaperReceiptTemplate { Id = scopedId };
            if (fallback is not null)
            {
                template.Operations = fallback.Operations;
                template.DocumentOperations = fallback.DocumentOperations;
            }
            else if (isRefund)
            {
                template.Operations = (await RefundNotificationContent.LoadAsync(database, cancellationToken, kind)).Write();
            }
            database.Add(template);
        }
        if (letter.ValueKind != JsonValueKind.Undefined || attachments is not null || document.LegacyDocumentRemoved is not null)
        {
            var email = EmailTemplateContent.Read(template.Operations);
            template.Operations = new EmailTemplateContent(
                letter.ValueKind == JsonValueKind.Undefined ? email.Operations : letter,
                attachments ?? email.Attachments, document.LegacyDocumentRemoved ?? email.LegacyDocumentRemoved).Write();
        }
        if (pdf is { } documentOperations) template.DocumentOperations = documentOperations.GetRawText();
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/papers/{paperId:guid}/certificate")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> GenerateCertificate(Guid id, Guid paperId, CertificateRequest request,
        CancellationToken cancellationToken)
    {
        if (!CertificateContent.IsValid(request)) return BadRequest("Проверьте параметры справки.");
        var document = await PrepareCertificate(id, paperId, request, cancellationToken);
        if (document is null) return NotFound();
        return PaperReceiptEmail.HasContent(document.Value)
            ? Ok(new PaperReceiptTemplateDocument(document.Value))
            : UnprocessableEntity(new { message = "Документ справки пуст." });
    }

    [HttpPost("{id:guid}/papers/{paperId:guid}/certificate/{format:regex(^pdf$|^docx$)}")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> GenerateCertificatePdf(Guid id, Guid paperId, CertificateRequest request,
        [FromServices] IPaperReceiptPdf pdf, CancellationToken cancellationToken, string format = "pdf")
    {
        if (!CertificateContent.IsValid(request)) return BadRequest("Проверьте параметры справки.");
        var document = await PrepareCertificate(id, paperId, request, cancellationToken);
        if (document is null) return NotFound();
        if (!PaperReceiptEmail.HasContent(document.Value))
            return UnprocessableEntity(new { message = "Документ справки пуст." });

        if (string.Equals(format, "docx", StringComparison.OrdinalIgnoreCase))
            return DownloadWord(document.Value, PaperPdfLayout.Certificate, "Справка.docx", cancellationToken);

        try
        {
            return File(await pdf.CreateAsync(document.Value, cancellationToken, PaperPdfLayout.Certificate), "application/pdf");
        }
        catch (PaperReceiptPdfException)
        {
            return UnprocessableEntity(new { message = "Не удалось сформировать PDF справки." });
        }
    }

    [HttpPost("{id:guid}/papers/{paperId:guid}/agreement/{format:regex(^pdf$|^docx$)}")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> GenerateAgreementPdf(Guid id, Guid paperId, AgreementRequest request,
        [FromServices] IPaperReceiptPdf pdf, CancellationToken cancellationToken, string format = "pdf")
    {
        if (!AgreementContent.IsValid(request))
            return BadRequest(new { message = "Проверьте параметры договора." });
        var source = await LoadPaperSource(id, paperId, cancellationToken);
        if (source is null) return NotFound();

        var operations = await LoadDocument(PaperReceiptTemplate.AgreementId, source.Kind, cancellationToken);
        if (operations is null)
            return UnprocessableEntity(new { message = "Шаблон договора не сохранён." });

        var template = ParseOperations(operations);
        var fields = await PaperReceiptFields.Resolve(database, source.Paper, source.Conference,
            PaperReceiptContent.UsesField(template, "coauthors"), cancellationToken);
        var document = AgreementContent.Render(template, fields, request);
        if (!PaperReceiptEmail.HasContent(document))
            return UnprocessableEntity(new { message = "Документ договора пуст." });

        if (string.Equals(format, "docx", StringComparison.OrdinalIgnoreCase))
            return DownloadWord(document, PaperPdfLayout.Agreement, "Договор.docx", cancellationToken);

        try
        {
            return File(await pdf.CreateAsync(document, cancellationToken, PaperPdfLayout.Agreement), "application/pdf", "Договор.pdf");
        }
        catch (PaperReceiptPdfException)
        {
            return UnprocessableEntity(new { message = "Не удалось сформировать PDF договора." });
        }
    }

    private IActionResult DownloadWord(JsonElement document, PaperPdfLayout layout, string name,
        CancellationToken cancellationToken)
    {
        try
        {
            return File(PaperReceiptWord.Create(document, layout, cancellationToken), PaperReceiptWord.ContentType, name);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return UnprocessableEntity(new { message = "Не удалось сформировать документ Word." });
        }
    }

    private Task<PaperSource?> LoadPaperSource(Guid id, Guid paperId, CancellationToken cancellationToken) =>
        (from paper in database.Set<ConferencePaper>().AsNoTracking()
         join conference in database.Set<ConferenceEntity>().AsNoTracking()
             on paper.ConferenceId equals conference.Id
         where conference.Id == id && paper.Id == paperId
         select new PaperSource(paper, conference.Name, conference.Kind))
        .SingleOrDefaultAsync(cancellationToken);

    private sealed record PaperSource(ConferencePaper Paper, string Conference, string Kind);

    private async Task<JsonElement?> PrepareCertificate(Guid id, Guid paperId, CertificateRequest request,
        CancellationToken cancellationToken)
    {
        var source = await LoadPaperSource(id, paperId, cancellationToken);
        if (source is null) return null;

        var template = await LoadCertificate(source.Kind, cancellationToken);
        var fields = await PaperReceiptFields.Resolve(database, source.Paper, source.Conference,
            PaperReceiptContent.UsesField(template, "coauthors"), cancellationToken);
        return CertificateContent.Render(template, fields, request);
    }

    [HttpGet("{id:guid}/papers/{paperId:guid}/receipt")]
    public async Task<IActionResult> Generate(Guid id, Guid paperId, CancellationToken cancellationToken)
    {
        var receipt = await PrepareReceipt(id, paperId, cancellationToken);
        return receipt is null
            ? NotFound()
            : Ok(new PaperReceiptTemplateDocument(receipt.Email.Operations, Revision: receipt.Revision,
                DocumentOperations: receipt.Document,
                LegacyDocumentRemoved: receipt.Email.LegacyDocumentRemoved ? true : null,
                Attachments: receipt.Email.Attachments));
    }

    [HttpGet("{id:guid}/papers/{paperId:guid}/receipt/document")]
    public async Task<IActionResult> GenerateDocument(Guid id, Guid paperId, CancellationToken cancellationToken)
    {
        var receipt = await PrepareReceipt(id, paperId, cancellationToken);
        return receipt is null ? NotFound() : Ok(new PaperReceiptTemplateDocument(receipt.Document));
    }

    [HttpPost("{id:guid}/papers/{paperId:guid}/receipt/send")]
    [TypeFilter(typeof(EmailAttemptFilter))]
    [RequestSizeLimit(4 * 1024)]
    public async Task<IActionResult> Send(Guid id, Guid paperId, PaperReceiptSendRequest request,
        [FromServices] IEmailSender sender, [FromServices] IPaperReceiptPdf pdf, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(403);

        var receipt = await PrepareReceipt(id, paperId, cancellationToken);
        if (receipt is null) return NotFound();
        if (request.Revision != receipt.Revision)
            return Conflict(new { message = "Данные изменились. Закройте окно и откройте предпросмотр заново." });
        if (!PaperReceiptEmail.HasContent(receipt.Email.Operations))
            return UnprocessableEntity(new { message = "Сопроводительное письмо пусто." });

        if (!receipt.Email.LegacyDocumentRemoved && !PaperReceiptEmail.HasContent(receipt.Document))
            return UnprocessableEntity(new { message = "Документ пуст." });

        var recipient = await database.Set<ConsumerEntity>().AsNoTracking()
            .Where(author => author.Id == receipt.AuthorId)
            .Select(author => author.Email)
            .SingleOrDefaultAsync(cancellationToken);
        recipient = recipient?.Trim();
        if (string.IsNullOrEmpty(recipient) || !EmailSettings.IsMailbox(recipient))
            return UnprocessableEntity(new { message = "В карточке автора нет корректного e-mail." });

        try
        {
            var attachment = !receipt.Email.LegacyDocumentRemoved
                ? await pdf.CreateAsync(receipt.Document, cancellationToken)
                : null;
            var body = await receipt.Email.CreateBodyAsync(pdf, attachment, cancellationToken);
            await sender.SendAsync(recipient, "Прием доклада", body, cancellationToken);
            return NoContent();
        }
        catch (EmailDeliveryUncertainException exception)
        {
            return Conflict(new { message = exception.Message, deliveryUnconfirmed = true });
        }
        catch (EmailDeliveryException error)
        {
            return UnprocessableEntity(new { message = error.Message });
        }
        catch (PaperReceiptPdfException)
        {
            return UnprocessableEntity(new { message = "Не удалось сформировать PDF для вложения." });
        }
    }

    private async Task<PreparedReceipt?> PrepareReceipt(Guid id, Guid paperId, CancellationToken cancellationToken)
    {
        var source = await LoadPaperSource(id, paperId, cancellationToken);
        if (source is null) return null;

        var template = await LoadTemplate(source.Kind, cancellationToken);
        var email = EmailTemplateContent.Read(template.Operations);
        var document = ParseOperations(template.DocumentOperations ?? "[]");
        var fields = await PaperReceiptFields.Resolve(database, source.Paper, source.Conference,
            email.UsesField("coauthors") || PaperReceiptContent.UsesField(document, "coauthors"),
            cancellationToken);
        var renderedEmail = email.MapOperations(ops => PaperReceiptContent.Render(ops, fields));
        var renderedDocument = PaperReceiptContent.Render(document, fields);
        var revisionInput = $"{id:N}{paperId:N}{source.Paper.AuthorId:N}\n{renderedEmail.Write()}\n{renderedDocument.GetRawText()}";
        var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(revisionInput)));
        return new PreparedReceipt(source.Paper.AuthorId, renderedEmail, renderedDocument, revision);
    }

    private async Task<PaperReceiptTemplate> LoadTemplate(string kind, CancellationToken cancellationToken) =>
        await PaperReceiptTemplate.LoadAsync(database, PaperReceiptTemplate.SharedId, kind, cancellationToken)
        ?? throw new PelicanDataConflictException("Общий шаблон уведомления отсутствует.");

    private static JsonElement ParseOperations(string operations) => PaperReceiptContent.ReadTemplate(operations);

    private static bool IsValidTemplate(JsonElement operations, bool allowPageBreaks, IReadOnlySet<string>? sharedKeys = null,
        bool certificate = false, bool agreement = false, bool refund = false) =>
        operations.ValueKind == JsonValueKind.Array &&
        Encoding.UTF8.GetByteCount(operations.GetRawText()) <= TemplateSizeLimit &&
        operations.EnumerateArray().Select((operation, index) => (operation, index)).All(item =>
            PaperReceiptContent.IsSupportedOperation(item.operation, sharedKeys, certificate, agreement, refund) ||
            (allowPageBreaks && (PaperReceiptContent.IsPageBreakOperation(item.operation) ||
                item.index == 0 && PaperPdfMargins.Read(item.operation) is not null)));

    private static bool IsValidAttachment(EmailTemplateAttachment? attachment, bool refund)
    {
        if (attachment is null || !IsValidAttachmentName(attachment.Name) ||
            (attachment.OriginalName is { } originalName && !IsValidAttachmentName(originalName)))
            return false;

        return attachment.Operations is { } operations
            ? attachment.Data is null && attachment.OriginalName is null && attachment.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) &&
                IsValidTemplate(operations, true, refund: refund) && (PaperReceiptEmail.HasContent(operations) ||
                    operations.EnumerateArray().Any(op => op.GetProperty("insert") is { ValueKind: JsonValueKind.Object } insert &&
                        insert.TryGetProperty("paperField", out _)))
            : attachment.Data is not null;
    }

    private static bool IsValidAttachmentName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 255 && name is not ("." or "..") &&
        !name.Any(ch => char.IsControl(ch) || ch is '/' or '\\');

    private sealed record PreparedReceipt(Guid AuthorId, EmailTemplateContent Email, JsonElement Document, string Revision);
}

public sealed record PaperReceiptTemplateDocument(JsonElement Operations = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PaperReceiptField>? Fields = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Revision = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? DocumentOperations = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<EmailTemplateAttachment>? Attachments = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? LegacyDocumentRemoved = null);

public sealed record PaperReceiptSendRequest([Required, StringLength(64, MinimumLength = 64)] string Revision, string? AttemptId = null);
