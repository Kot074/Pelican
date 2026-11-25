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
        Branches.All(branch => branch is not null && branch.Field is { Length: > 0 } &&
            knownField(branch.Field) && branch.Operator is "equals" or "notEquals" or "filled" or "empty" &&
            IsText(branch.Value) && IsText(branch.Text));

    internal string Resolve(IReadOnlyDictionary<string, string> fields)
    {
        foreach (var branch in Branches)
        {
            var value = fields.GetValueOrDefault(branch.Field, "").Trim();
            var equal = string.Equals(value, branch.Value.Trim(), StringComparison.OrdinalIgnoreCase);
            var matches = branch.Operator switch
            {
                "equals" => equal,
                "notEquals" => !equal,
                "filled" => value.Length > 0,
                "empty" => value.Length == 0,
                _ => false
            };
            if (matches) return branch.Text;
        }
        return Otherwise;
    }

    private static bool IsText(string? text) =>
        text is { Length: <= 2000 } && !text.Contains('\r') && !text.Contains('\n');
}

internal sealed record TemplateBranch(string Field, string Operator, string Value, string Text);
