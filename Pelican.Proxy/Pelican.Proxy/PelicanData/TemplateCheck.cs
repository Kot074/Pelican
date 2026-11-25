using System.Globalization;
using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

internal sealed record TemplateCheck(string Field, string Operator, string Value)
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly IReadOnlyDictionary<string, string> ValueTypes =
        PaperReceiptFields.Catalog.Concat(CertificateContent.Fields).ToDictionary(field => field.Key, field => field.ValueType);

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

    internal bool IsValid(Func<string, bool> knownField)
    {
        if (Field is not { Length: > 0 } || !knownField(Field) ||
            Value is not { Length: <= 2000 } || Value.Contains('\r') || Value.Contains('\n')) return false;

        return Operator switch
        {
            "equals" or "notEquals" or "filled" or "empty" => true,
            "contains" => ValueTypes.GetValueOrDefault(Field, "text") == "text" && !string.IsNullOrWhiteSpace(Value),
            "greater" or "less" => CompareOrdered(ValueTypes.GetValueOrDefault(Field, "text"), Value.Trim(), Value.Trim()) == 0,
            _ => false
        };
    }

    internal bool Matches(IReadOnlyDictionary<string, string> fields)
    {
        var value = fields.GetValueOrDefault(Field, "").Trim();
        var type = ValueTypes.GetValueOrDefault(Field, "text");
        var filled = type == "checkbox" ? value == "Да" : value.Length > 0;
        return Operator switch
        {
            "equals" => Equal(type, value, Value.Trim()),
            "notEquals" => !Equal(type, value, Value.Trim()),
            "contains" => type == "text" && !string.IsNullOrWhiteSpace(Value) &&
                value.Contains(Value.Trim(), StringComparison.OrdinalIgnoreCase),
            "greater" => CompareOrdered(type, value, Value.Trim()) > 0,
            "less" => CompareOrdered(type, value, Value.Trim()) < 0,
            "filled" => filled,
            "empty" => !filled,
            _ => false
        };
    }

    private static bool Equal(string type, string current, string expected)
    {
        if (string.Equals(current, expected, StringComparison.OrdinalIgnoreCase)) return true;
        return type switch
        {
            "date" or "number" => CompareOrdered(type, current, expected) == 0,
            "month" => TryMonth(current, out var currentMonth) && TryMonth(expected, out var expectedMonth) &&
                currentMonth == expectedMonth,
            "time" => TryTime(current, out var currentTime) && TryTime(expected, out var expectedTime) &&
                currentTime == expectedTime,
            _ => false
        };
    }

    private static int? CompareOrdered(string type, string current, string expected) => type switch
    {
        "date" when TryDate(current, out var date) && TryDate(expected, out var expectedDate) =>
            date.CompareTo(expectedDate),
        "number" when TryNumber(current, out var number) && TryNumber(expected, out var expectedNumber) =>
            number.CompareTo(expectedNumber),
        _ => null
    };

    private static bool TryDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value, ["yyyy-MM-dd", "dd.MM.yyyy", "d MMMM yyyy 'года'"],
            Russian, DateTimeStyles.None, out date);

    private static bool TryMonth(string value, out DateOnly month) =>
        DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out month) ||
        DateOnly.TryParseExact("1 " + value, "d MMMM yyyy 'года'", Russian, DateTimeStyles.None, out month);

    private static bool TryTime(string value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static bool TryNumber(string value, out decimal number) =>
        decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture, out number);
}
