using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pelican.Proxy.PelicanData;

internal static class PaperReceiptContent
{
    private const string Visibility = "templateVisibility";
    private const int MaxImageBytes = 512 * 1024;

    internal static bool IsSupportedOperation(JsonElement operation, IReadOnlySet<string>? sharedKeys = null,
        bool certificate = false) =>
        operation.ValueKind == JsonValueKind.Object &&
        operation.TryGetProperty("insert", out var insert) &&
        operation.EnumerateObject().All(property =>
            property.NameEquals("insert") ||
            (property.NameEquals("attributes") && property.Value.ValueKind == JsonValueKind.Object
                && property.Value.EnumerateObject().All(attribute => attribute.NameEquals(Visibility)
                    ? IsVisibilityTarget(insert) && TemplateCheck.Read(attribute.Value)?.IsValid(
                        field => IsKnownField(field, sharedKeys, certificate)) == true
                    : IsSupportedAttribute(attribute, insert, property.Value)))) &&
        (insert.ValueKind == JsonValueKind.String || IsSupportedEmbed(insert, sharedKeys, certificate));

    internal static bool IsPageBreakOperation(JsonElement operation) =>
        operation.ValueKind == JsonValueKind.Object && operation.EnumerateObject().Count() == 1 &&
        operation.TryGetProperty("insert", out var insert) && insert.ValueKind == JsonValueKind.Object &&
        insert.EnumerateObject().Count() == 1 && insert.TryGetProperty("pageBreak", out var pageBreak) &&
        pageBreak.ValueKind == JsonValueKind.True;

    internal static bool IsLineBreak(JsonElement insert) =>
        insert.ValueKind == JsonValueKind.Object && insert.EnumerateObject().Count() == 1 &&
        insert.TryGetProperty("lineBreak", out var lineBreak) && lineBreak.ValueKind == JsonValueKind.True;

    internal static bool UsesField(JsonElement operations, string field) => operations.EnumerateArray()
        .Any(operation =>
        {
            var insert = operation.GetProperty("insert");
            return GetField(insert) == field || GetVisibility(operation)?.Field == field ||
                (GetCondition(insert, out var condition, out _) &&
                    TemplateCondition.Read(condition)?.Branches.Any(branch => branch.Field == field) == true);
        });

    internal static JsonElement Render(JsonElement operations, IReadOnlyDictionary<string, string> fields)
    {
        var rendered = new JsonArray();
        foreach (var operation in operations.EnumerateArray())
        {
            var insert = operation.GetProperty("insert");
            if (GetCondition(insert, out var condition, out var paragraph))
            {
                var text = TemplateCondition.Read(condition)?.Resolve(fields);
                if (string.IsNullOrWhiteSpace(text)) continue;
                var branch = operation.Deserialize<JsonObject>()!;
                branch["insert"] = text;
                rendered.Add(branch);
                if (paragraph) rendered.Add(new JsonObject { ["insert"] = "\n" });
                continue;
            }

            if (GetVisibility(operation) is { } visibility && !visibility.Matches(fields)) continue;
            var field = GetField(insert);
            var value = field is null ? null : fields.GetValueOrDefault(field, "");
            if (value == "") continue;

            var output = operation.Deserialize<JsonObject>()!;
            if (value is not null) output["insert"] = value.ReplaceLineEndings(" ");
            if (output["attributes"] is JsonObject attributes)
            {
                attributes.Remove("header");
                attributes.Remove(Visibility);
                if (attributes.Count == 0) output.Remove("attributes");
            }
            rendered.Add(output);
        }

        return JsonSerializer.SerializeToElement(rendered);
    }

    private static TemplateCheck? GetVisibility(JsonElement operation) =>
        operation.TryGetProperty("attributes", out var attributes) && attributes.TryGetProperty(Visibility, out var value)
            ? TemplateCheck.Read(value) : null;

    private static bool IsVisibilityTarget(JsonElement insert) => GetField(insert) is not null ||
        (insert.ValueKind == JsonValueKind.String && (insert.GetString() ?? "").IndexOfAny(['\r', '\n']) < 0);

    private static bool GetCondition(JsonElement insert, out JsonElement condition, out bool paragraph)
    {
        condition = default;
        paragraph = false;
        if (insert.ValueKind != JsonValueKind.Object) return false;
        paragraph = insert.TryGetProperty("templateConditionalParagraph", out condition);
        return paragraph || insert.TryGetProperty("templateConditionalText", out condition);
    }

    private static string? GetField(JsonElement insert) =>
        insert.ValueKind == JsonValueKind.Object && insert.TryGetProperty("paperField", out var field)
            && field.ValueKind == JsonValueKind.String ? field.GetString() : null;

    internal static int? TableDimension(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: >= 3 and <= 6 } text ||
            text[0] == '0' || !text.EndsWith("px", StringComparison.Ordinal)) return null;

        return int.TryParse(text.AsSpan(0, text.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture,
            out var size) && size is >= 1 and <= 4096 ? size : null;
    }

    internal static int CellSpan(string? value) =>
        value is { Length: >= 1 and <= 3 } && value[0] != '0' &&
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var span) &&
        span is >= 2 and <= 999 ? span : 1;

    private static bool IsSupportedAttribute(JsonProperty property, JsonElement insert, JsonElement attributes) => property.Name switch
    {
        "bold" or "italic" or "underline" => property.Value.ValueKind == JsonValueKind.True,
        "font" => property.Value.ValueKind == JsonValueKind.String
            && property.Value.GetString() is "arial" or "georgia" or "times" or "verdana" or "courier",
        "size" => property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is
            "8pt" or "9pt" or "10pt" or "11pt" or "12pt" or "14pt" or "16pt" or "18pt" or
            "20pt" or "22pt" or "24pt" or "26pt" or "28pt" or "36pt" or "48pt" or "72pt",
        "color" => property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: 7 } color
            && color[0] == '#' && uint.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _),
        "tableBorder" => property.Value.ValueKind == JsonValueKind.String
            && property.Value.GetString() is "dashed" or "dotted" or "transparent",
        "tableColumnWidth" or "tableRowHeight" => IsTableCell(insert, attributes)
            && TableDimension(property.Value) is not null,
        "tableAlignment" => IsTableCell(insert, attributes) && property.Value.ValueKind == JsonValueKind.String
            && property.Value.GetString() is "left" or "center" or "right",
        "tableVerticalAlign" => IsTableCell(insert, attributes) && property.Value.ValueKind == JsonValueKind.String
            && property.Value.GetString() is "top" or "middle" or "bottom",
        "tableColSpan" or "tableRowSpan" => IsTableCell(insert, attributes) && property.Value.ValueKind == JsonValueKind.String
            && CellSpan(property.Value.GetString()) > 1,
        "cellAlign" => IsTableCell(insert, attributes) && IsParagraphAlignment(property.Value),
        "cellList" => IsTableCell(insert, attributes) && IsParagraphList(property.Value),
        "cellFirstLineIndent" => IsTableCell(insert, attributes) && IsFirstLineIndent(property.Value),
        "paragraphAlign" => IsLineBreak(insert) && IsParagraphAlignment(property.Value),
        "paragraphList" => IsLineBreak(insert) && IsParagraphList(property.Value),
        "paragraphFirstLineIndent" => IsLineBreak(insert) && IsFirstLineIndent(property.Value),
        "firstLineIndent" => IsLineEnding(insert) && !attributes.TryGetProperty("table", out _)
            && IsFirstLineIndent(property.Value),
        "table" or "list" or "link" or "align" or "alt" => property.Value.ValueKind == JsonValueKind.String,
        "width" or "height" => property.Value.ValueKind is JsonValueKind.Number or JsonValueKind.String,
        "header" => property.Value.ValueKind == JsonValueKind.Number,
        _ => false
    };

    private static bool IsParagraphAlignment(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is "left" or "center" or "right" or "justify";

    private static bool IsParagraphList(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is "ordered" or "bullet";

    private static bool IsFirstLineIndent(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && value.GetString() == "1";

    private static bool IsLineEnding(JsonElement insert) =>
        insert.ValueKind == JsonValueKind.String && insert.GetString() is { Length: > 0 } text
        && text.All(character => character == '\n');

    private static bool IsTableCell(JsonElement insert, JsonElement attributes) =>
        IsLineEnding(insert)
        && attributes.TryGetProperty("table", out var table) && table.ValueKind == JsonValueKind.String;

    private static bool IsSupportedEmbed(JsonElement insert, IReadOnlySet<string>? sharedKeys, bool certificate)
    {
        if (insert.ValueKind != JsonValueKind.Object || insert.EnumerateObject().Count() != 1) return false;
        if (IsLineBreak(insert) || (certificate && CertificateContent.IsCondition(insert))) return true;
        if (GetField(insert) is { } field) return IsKnownField(field, sharedKeys, certificate);
        if (GetCondition(insert, out var condition, out _))
            return TemplateCondition.Read(condition)?.IsValid(key => IsKnownField(key, sharedKeys, certificate)) == true;
        return insert.TryGetProperty("image", out var image) && image.ValueKind == JsonValueKind.String
            && IsSupportedImage(image.GetString()!);
    }

    private static bool IsKnownField(string field, IReadOnlySet<string>? sharedKeys, bool certificate) =>
        PaperReceiptFields.Contains(field) || (certificate && CertificateContent.Fields.Any(item => item.Key == field)) ||
        (sharedKeys?.Contains(field) ?? Guid.TryParseExact(field, "N", out _));

    private static bool IsSupportedImage(string value)
    {
        var comma = value.IndexOf(',');
        if (comma < 0) return false;
        var encoded = value.AsSpan(comma + 1);
        if (encoded.Length == 0 || encoded.Length > (MaxImageBytes + 2) / 3 * 4) return false;
        var bytes = new byte[encoded.Length / 4 * 3];
        if (!Convert.TryFromBase64Chars(encoded, bytes, out var length) || length > MaxImageBytes) return false;

        var image = bytes.AsSpan(0, length);
        return value[..comma] switch
        {
            "data:image/png;base64" => image.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "data:image/jpeg;base64" => image.StartsWith(new byte[] { 255, 216, 255 }),
            "data:image/gif;base64" => image.StartsWith("GIF87a"u8) || image.StartsWith("GIF89a"u8),
            "data:image/webp;base64" => image.Length >= 12 && image.StartsWith("RIFF"u8) && image[8..].StartsWith("WEBP"u8),
            _ => false
        };
    }
}
