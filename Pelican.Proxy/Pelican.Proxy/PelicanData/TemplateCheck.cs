using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

internal sealed record TemplateCheck(string Field, string Operator, string Value)
{
    internal static TemplateCheck[]? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) return null;
        return Read(value.GetString()!);
    }

    internal static TemplateCheck[]? Read(string value)
    {
        try
        {
            return value.TrimStart().StartsWith('[')
                ? JsonSerializer.Deserialize<TemplateCheck[]>(value, JsonSerializerOptions.Web)
                : JsonSerializer.Deserialize<TemplateCheck>(value, JsonSerializerOptions.Web) is { } check ? [check] : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal bool IsValid(Func<string, bool> knownField) =>
        Field is { Length: > 0 } && knownField(Field) &&
        Operator is "equals" or "notEquals" or "filled" or "empty" &&
        Value is { Length: <= 2000 } && !Value.Contains('\r') && !Value.Contains('\n');

    internal bool Matches(IReadOnlyDictionary<string, string> fields)
    {
        var value = fields.GetValueOrDefault(Field, "").Trim();
        var equal = string.Equals(value, Value.Trim(), StringComparison.OrdinalIgnoreCase);
        var filled = Field is ("certificateIndexedValue" or "noPrintedCopy")
            ? value == "Да" : value.Length > 0;
        return Operator switch
        {
            "equals" => equal,
            "notEquals" => !equal,
            "filled" => filled,
            "empty" => !filled,
            _ => false
        };
    }
}
