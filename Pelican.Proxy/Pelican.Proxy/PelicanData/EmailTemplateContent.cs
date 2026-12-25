using System.Text.Json;
using MimeKit;

namespace Pelican.Proxy.PelicanData;

public sealed record EmailTemplateAttachment(string Name, JsonElement? Operations = null, byte[]? Data = null, string? OriginalName = null);

internal sealed record EmailTemplateContent(JsonElement Operations, IReadOnlyList<EmailTemplateAttachment> Attachments,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool LegacyDocumentRemoved = false)
{
    internal const int AttachmentSizeLimit = 20 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    internal static EmailTemplateContent Read(string value)
    {
        using var json = JsonDocument.Parse(value);
        return json.RootElement.ValueKind == JsonValueKind.Array
            ? new(StoredTemplateUpgrade.Convert(json.RootElement.Clone()), [])
            : json.RootElement.Deserialize<EmailTemplateContent>(JsonOptions)!;
    }

    internal string Write() => Attachments.Count == 0 && !LegacyDocumentRemoved ? Operations.GetRawText() : JsonSerializer.Serialize(this, JsonOptions);

    internal static int AttachmentSize(IReadOnlyList<EmailTemplateAttachment> attachments) =>
        JsonSerializer.SerializeToUtf8Bytes(attachments, JsonOptions).Length;

    internal bool UsesField(string key) => PaperReceiptContent.UsesField(Operations, key) ||
        Attachments.Any(attachment => attachment.Operations is { } operations && PaperReceiptContent.UsesField(operations, key));

    internal EmailTemplateContent MapOperations(Func<JsonElement, JsonElement> map) =>
        new(map(Operations), Attachments.Select(attachment => attachment.Operations is { } ops
            ? attachment with { Operations = map(ops) }
            : attachment).ToArray(), LegacyDocumentRemoved);

    internal async Task<MimeEntity> CreateBodyAsync(IPaperReceiptPdf pdf, byte[]? legacyPdf, CancellationToken ct)
    {
        var files = new List<(string Name, byte[] Data, ContentType ContentType)>();
        foreach (var attachment in Attachments)
        {
            if (attachment.Operations is { } operations)
                files.Add((attachment.Name, await pdf.CreateAsync(operations, ct), new ContentType("application", "pdf")));
            else
                files.Add((attachment.Name, attachment.Data!, ContentType.Parse(MimeTypes.GetMimeType(attachment.OriginalName ?? attachment.Name))));
        }

        return PaperReceiptEmail.CreateBody(Operations, legacyPdf, files);
    }
}
