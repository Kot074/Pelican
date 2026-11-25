using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pelican.Proxy.PelicanData;

internal static class StoredTemplateUpgrade
{
    internal static JsonElement Convert(JsonElement operations)
    {
        if (!operations.EnumerateArray().Any(operation => OldKind(operation) is not null)) return operations;

        var result = new JsonArray();
        foreach (var operation in operations.EnumerateArray())
        {
            var insert = operation.GetProperty("insert");
            switch (OldKind(operation))
            {
                case "certificateIndexed":
                    if (Append(result, operation, insert.GetProperty("certificateIndexed").GetString(),
                        [new("certificateIndexedValue", "filled", "")]))
                        result.Add(new JsonObject { ["insert"] = "\n" });
                    break;
                case "certificateGender":
                    var gender = insert.GetProperty("certificateGender");
                    AppendBranches(result, operation,
                        [
                            new("certificateGenderValue", "equals", "Мужской", gender.GetProperty("male").GetString()!),
                            new("certificateGenderValue", "equals", "Женский", gender.GetProperty("female").GetString()!)
                        ], gender.GetProperty("neutral").GetString(), false);
                    break;
                case { } kind:
                    var condition = insert.GetProperty(kind).Deserialize<StoredCondition>(JsonSerializerOptions.Web)!;
                    AppendBranches(result, operation, condition.Branches, condition.Otherwise,
                        kind == "templateConditionalParagraph");
                    break;
                default:
                    result.Add(operation.Deserialize<JsonObject>());
                    break;
            }
        }
        return JsonSerializer.SerializeToElement(result);
    }

    private static string? OldKind(JsonElement operation)
    {
        var insert = operation.GetProperty("insert");
        if (insert.ValueKind != JsonValueKind.Object) return null;
        foreach (var property in insert.EnumerateObject())
            return property.Name is "certificateIndexed" or "certificateGender" or
                "templateConditionalText" or "templateConditionalParagraph" ? property.Name : null;
        return null;
    }

    private static void AppendBranches(JsonArray output, JsonElement operation, StoredBranch[] branches, string? otherwise,
        bool paragraph)
    {
        var excluded = new List<TemplateCheck>();
        var previousCount = output.Count;
        foreach (var branch in branches)
        {
            var check = new TemplateCheck(branch.Field, branch.Operator, branch.Value);
            // The previous branch renderer treated both checkbox labels as populated text.
            if (check.Field is "certificateIndexedValue" or "noPrintedCopy" && check.Operator is "empty" or "filled")
                check = check with { Operator = check.Operator == "empty" ? "equals" : "notEquals", Value = "" };
            Append(output, operation, branch.Text, [.. excluded, check]);
            excluded.Add(check with { Operator = check.Operator switch
            {
                "equals" => "notEquals",
                "notEquals" => "equals",
                "empty" => "filled",
                _ => "empty"
            }});
        }
        Append(output, operation, otherwise, [.. excluded]);
        if (paragraph && output.Count != previousCount) output.Add(new JsonObject { ["insert"] = "\n" });
    }

    private static bool Append(JsonArray output, JsonElement source, string? text, TemplateCheck[] checks)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var operation = source.Deserialize<JsonObject>()!;
        operation["insert"] = text;
        var attributes = operation["attributes"] as JsonObject;
        if (attributes is null)
        {
            attributes = new JsonObject();
            operation["attributes"] = attributes;
        }
        attributes["templateVisibility"] = checks.Length == 1
            ? JsonSerializer.Serialize(checks[0], JsonSerializerOptions.Web)
            : JsonSerializer.Serialize(checks, JsonSerializerOptions.Web);
        output.Add(operation);
        return true;
    }

    private sealed record StoredCondition(StoredBranch[] Branches, string Otherwise);
    private sealed record StoredBranch(string Field, string Operator, string Value, string Text);
}
