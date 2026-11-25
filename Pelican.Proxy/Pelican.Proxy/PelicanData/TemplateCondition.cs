using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

internal sealed record TemplateCondition(TemplateBranch[] Branches, string Otherwise)
{
    internal static TemplateCondition? Read(JsonElement value)
    {
        try
        {
            return value.Deserialize<TemplateCondition>(JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal bool IsValid(Func<string, bool> knownField) =>
        Branches is { Length: >= 1 and <= 12 } && IsText(Otherwise) &&
        Branches.All(branch => branch is not null && branch.Check.IsValid(knownField) && IsText(branch.Text));

    internal string Resolve(IReadOnlyDictionary<string, string> fields)
    {
        foreach (var branch in Branches)
        {
            if (branch.Check.Matches(fields, checkboxPresence: false)) return branch.Text;
        }
        return Otherwise;
    }

    private static bool IsText(string? text) =>
        text is { Length: <= 2000 } && !text.Contains('\r') && !text.Contains('\n');
}

internal sealed record TemplateBranch(string Field, string Operator, string Value, string Text)
{
    internal TemplateCheck Check => new(Field, Operator, Value);
}

internal sealed record TemplateCheck(string Field, string Operator, string Value)
{
    internal static TemplateCheck? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) return null;
        try
        {
            return JsonSerializer.Deserialize<TemplateCheck>(value.GetString()!, JsonSerializerOptions.Web);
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

    internal bool Matches(IReadOnlyDictionary<string, string> fields, bool checkboxPresence = true)
    {
        var value = fields.GetValueOrDefault(Field, "").Trim();
        var equal = string.Equals(value, Value.Trim(), StringComparison.OrdinalIgnoreCase);
        var filled = checkboxPresence && Field is ("certificateIndexedValue" or "noPrintedCopy")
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
