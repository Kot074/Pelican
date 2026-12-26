using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pelican.Proxy.PelicanData;

internal static class PaperReceiptContent
{
    private const string Visibility = "templateVisibility";
    private const int MaxImageBytes = 512 * 1024;

    internal static bool IsSupportedOperation(JsonElement operation, IReadOnlySet<string>? sharedKeys = null,
        bool certificate = false, bool agreement = false, bool refund = false) =>
        operation.ValueKind == JsonValueKind.Object &&
        operation.TryGetProperty("insert", out var insert) &&
        operation.EnumerateObject().All(property =>
            property.NameEquals("insert") ||
            (property.NameEquals("attributes") && property.Value.ValueKind == JsonValueKind.Object
                && property.Value.EnumerateObject().All(attribute => attribute.NameEquals(Visibility)
                    ? IsVisibilityTarget(insert) && TemplateCheck.Read(attribute.Value) is { Length: >= 1 and <= 12 } checks &&
                        checks.All(check => check is not null && check.IsValid(field => IsKnownField(field, sharedKeys, certificate, agreement, refund)))
                    : IsSupportedAttribute(attribute, insert, property.Value)))) &&
        (insert.ValueKind == JsonValueKind.String || IsSupportedEmbed(insert, sharedKeys, certificate, agreement, refund));

    internal static bool IsPageBreakOperation(JsonElement operation) =>
        operation.ValueKind == JsonValueKind.Object && operation.EnumerateObject().Count() == 1 &&
        operation.TryGetProperty("insert", out var insert) && insert.ValueKind == JsonValueKind.Object &&
        insert.EnumerateObject().Count() == 1 && insert.TryGetProperty("pageBreak", out var pageBreak) &&
        pageBreak.ValueKind == JsonValueKind.True;

    internal static bool IsLineBreak(JsonElement insert) =>
        insert.ValueKind == JsonValueKind.Object && insert.EnumerateObject().Count() == 1 &&
        insert.TryGetProperty("lineBreak", out var lineBreak) && lineBreak.ValueKind == JsonValueKind.True;

    internal static JsonElement ReadTemplate(string value) =>
        StoredTemplateUpgrade.Convert(JsonSerializer.Deserialize<JsonElement>(value));

    internal static JsonElement WithSharedFieldKeys(JsonElement operations, IReadOnlyDictionary<string, string> aliases)
    {
        if (aliases.Count == 0) return operations;

        var result = new JsonArray();
        foreach (var operation in operations.EnumerateArray())
        {
            var output = operation.Deserialize<JsonObject>()!;
            var field = GetField(operation.GetProperty("insert"));
            if (field is not null && aliases.TryGetValue(field, out var key))
                output["insert"] = new JsonObject { ["paperField"] = key };
            if (GetVisibility(operation) is { } checks && checks.Any(check => aliases.ContainsKey(check.Field)))
            {
                var updated = checks.Select(check => aliases.TryGetValue(check.Field, out var shortKey)
                    ? check with { Field = shortKey } : check).ToArray();
                output["attributes"]![Visibility] = updated.Length == 1
                    ? JsonSerializer.Serialize(updated[0], JsonSerializerOptions.Web)
                    : JsonSerializer.Serialize(updated, JsonSerializerOptions.Web);
            }
            result.Add(output);
        }
        return JsonSerializer.SerializeToElement(result);
    }

    internal static bool UsesField(JsonElement operations, string field) => operations.EnumerateArray().Any(operation =>
        GetField(operation.GetProperty("insert")) == field ||
        GetVisibility(operation)?.Any(check => check.Field == field) == true);

    internal static JsonElement Render(JsonElement operations, IReadOnlyDictionary<string, string> fields)
    {
        var rendered = new JsonArray();
        var hiddenText = false;
        var visibleContent = false;
        foreach (var operation in operations.EnumerateArray())
        {
            var insert = operation.GetProperty("insert");
            if (PaperPdfMargins.Read(operation) is not null)
            {
                rendered.Add(operation.Deserialize<JsonObject>());
                continue;
            }
            if (GetVisibility(operation) is { } checks && checks.Any(check => !check.Matches(fields)))
            {
                hiddenText = true;
                continue;
            }

            var field = GetField(insert);
            var value = field is null ? null : fields.GetValueOrDefault(field, "");
            if (value == "") continue;

            var output = operation.Deserialize<JsonObject>()!;
            var attributes = output["attributes"] as JsonObject;
            if (value is not null) output["insert"] = value.ReplaceLineEndings(" ");
            if (output["insert"] is JsonValue inserted && inserted.TryGetValue<string>(out var text))
            {
                var lineEnd = text.IndexOf('\n');
                if (lineEnd == 0 && hiddenText && !visibleContent && attributes?["table"] is null)
                {
                    text = text[1..];
                    output["insert"] = text;
                }
                if (lineEnd >= 0)
                {
                    hiddenText = false;
                    visibleContent = text[(text.LastIndexOf('\n') + 1)..].Length > 0;
                }
                else
                {
                    visibleContent |= text.Length > 0;
                }
                if (text.Length == 0) continue;
            }
            else
            {
                visibleContent = true;
            }

            if (attributes is not null)
            {
                attributes.Remove("header");
                attributes.Remove(Visibility);
                if (attributes.Count == 0) output.Remove("attributes");
            }
            rendered.Add(output);
        }

        return JsonSerializer.SerializeToElement(rendered);
    }

    private static TemplateCheck[]? GetVisibility(JsonElement operation) =>
        operation.TryGetProperty("attributes", out var attributes) && attributes.TryGetProperty(Visibility, out var value)
            ? TemplateCheck.Read(value) : null;

    private static bool IsVisibilityTarget(JsonElement insert) => GetField(insert) is not null ||
        (insert.ValueKind == JsonValueKind.String && (insert.GetString() ?? "").IndexOfAny(['\r', '\n']) < 0);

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
        "font" => IsFont(property.Value),
        "size" => IsFontSize(property.Value),
        "listMarkerBold" or "listMarkerItalic" => IsOrderedListLine(insert, attributes) &&
            property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() == "1",
        "listMarkerFont" => IsOrderedListLine(insert, attributes) && IsFont(property.Value),
        "listMarkerSize" => IsOrderedListLine(insert, attributes) && IsFontSize(property.Value),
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
        "listNumber" => IsLineEnding(insert) && attributes.TryGetProperty("list", out var list) &&
            list.ValueKind == JsonValueKind.String && list.GetString() == "ordered" &&
            property.Value.ValueKind == JsonValueKind.String && ListNumber(property.Value.GetString()) is not null,
        "listLevel" => IsLineEnding(insert) && !attributes.TryGetProperty("table", out _) &&
            attributes.TryGetProperty("list", out var parentList) &&
            parentList.ValueKind == JsonValueKind.String && parentList.GetString() == "ordered" &&
            property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() == "2",
        "table" or "list" or "link" or "align" or "alt" => property.Value.ValueKind == JsonValueKind.String,
        "width" or "height" => property.Value.ValueKind is JsonValueKind.Number or JsonValueKind.String,
        "header" => property.Value.ValueKind == JsonValueKind.Number,
        _ => false
    };

    private static bool IsOrderedListLine(JsonElement insert, JsonElement attributes) =>
        IsLineEnding(insert) && !attributes.TryGetProperty("table", out _) &&
        attributes.TryGetProperty("list", out var list) && list.ValueKind == JsonValueKind.String &&
        list.GetString() == "ordered";

    private static bool IsFont(JsonElement value) => value.ValueKind == JsonValueKind.String &&
        value.GetString() is "arial" or "georgia" or "times" or "verdana" or "courier";

    private static bool IsFontSize(JsonElement value) => value.ValueKind == JsonValueKind.String &&
        value.GetString() is "8pt" or "9pt" or "10pt" or "11pt" or "12pt" or "14pt" or "16pt" or "18pt" or
            "20pt" or "22pt" or "24pt" or "26pt" or "28pt" or "36pt" or "48pt" or "72pt";

    internal static bool HasListMarkerStyle(JsonElement attributes) => attributes.ValueKind == JsonValueKind.Object &&
        (attributes.TryGetProperty("listMarkerBold", out _) || attributes.TryGetProperty("listMarkerItalic", out _) ||
         attributes.TryGetProperty("listMarkerFont", out _) || attributes.TryGetProperty("listMarkerSize", out _));

    internal static int? ListNumber(string? value) =>
        value is { Length: >= 1 and <= 9 } && value[0] != '0' &&
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0 ? number : null;

    internal struct ListNumbering
    {
        private int parent;
        private int child;

        internal string Next(int? number, bool nested)
        {
            if (nested)
            {
                if (parent == 0) parent = 1;
                child = number ?? child + 1;
                return FormattableString.Invariant($"{parent}.{child}");
            }

            parent = number ?? parent + 1;
            child = 0;
            return parent.ToString(CultureInfo.InvariantCulture);
        }
    }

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

    private static bool IsSupportedEmbed(JsonElement insert, IReadOnlySet<string>? sharedKeys, bool certificate, bool agreement, bool refund)
    {
        if (insert.ValueKind != JsonValueKind.Object || insert.EnumerateObject().Count() != 1) return false;
        if (IsLineBreak(insert)) return true;
        if (GetField(insert) is { } field) return IsKnownField(field, sharedKeys, certificate, agreement, refund);
        return insert.TryGetProperty("image", out var image) && image.ValueKind == JsonValueKind.String
            && IsSupportedImage(image.GetString()!);
    }

    private static bool IsKnownField(string field, IReadOnlySet<string>? sharedKeys, bool certificate, bool agreement, bool refund) =>
        PaperReceiptFields.Contains(field) || (certificate && CertificateContent.Fields.Any(item => item.Key == field)) ||
        (agreement && AgreementContent.Fields.Any(item => item.Key == field)) ||
        (refund && RefundNotificationContent.Fields.Any(item => item.Key == field)) ||
        (sharedKeys?.Contains(field) ?? (Guid.TryParseExact(field, "N", out _) ||
            (field.Length == 4 && field.All(char.IsAsciiDigit))));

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
