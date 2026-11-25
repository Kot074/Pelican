using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pelican.Proxy.PelicanData;

public sealed record CertificateRequest(string? Gender, string? Number, DateOnly Date, int ReleaseMonth,
    int ReleaseYear, bool Indexed);

internal static class CertificateContent
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    internal static IReadOnlyList<PaperReceiptField> Fields { get; } =
    [
        new("certificateNumber", "Номер конференции", "paper"),
        new("certificateDate", "Дата конференции", "paper"),
        new("certificateRelease", "Выход сборника запланирован на", "paper"),
        new("certificateGenderValue", "Пол автора (Мужской / Женский)", "author"),
        new("certificateIndexedValue", "Индексация в РИНЦ (Да / Нет)", "paper")
    ];

    internal static bool IsValid(CertificateRequest request) =>
        request.Gender is null or "" or "male" or "female" &&
        request.Number is { Length: >= 1 and <= 100 } number && !string.IsNullOrWhiteSpace(number) &&
        number.All(character => character is >= ' ' and <= '~') &&
        request.Date != default && request.ReleaseMonth is >= 1 and <= 12 &&
        request.ReleaseYear is >= 1 and <= 9999;

    internal static bool IsCondition(JsonElement insert)
    {
        if (insert.TryGetProperty("certificateIndexed", out var paragraph))
            return IsText(paragraph);
        return insert.TryGetProperty("certificateGender", out var variants) &&
            variants.ValueKind == JsonValueKind.Object && variants.EnumerateObject().Count() == 3 &&
            new[] { "male", "female", "neutral" }.All(key =>
                variants.TryGetProperty(key, out var variant) && IsText(variant));
    }

    private static bool IsText(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is { Length: <= 2000 } text &&
        !text.Contains('\r') && !text.Contains('\n');

    internal static JsonElement Render(JsonElement template, IReadOnlyDictionary<string, string> fields,
        CertificateRequest request)
    {
        var values = new Dictionary<string, string>(fields)
        {
            ["certificateNumber"] = request.Number!.Trim(),
            ["certificateGenderValue"] = request.Gender switch
            {
                "male" => "Мужской",
                "female" => "Женский",
                _ => ""
            },
            ["certificateIndexedValue"] = request.Indexed ? "Да" : "Нет",
            ["certificateDate"] = request.Date.ToString("d MMMM yyyy 'года'", Russian),
            ["certificateRelease"] = new DateOnly(request.ReleaseYear, request.ReleaseMonth, 1)
                .ToString("MMMM yyyy 'года'", Russian)
        };
        var operations = new JsonArray();
        foreach (var operation in PaperReceiptContent.Render(template, values).EnumerateArray())
        {
            var insert = operation.GetProperty("insert");
            var output = operation.Deserialize<JsonObject>()!;
            if (insert.ValueKind == JsonValueKind.Object && insert.TryGetProperty("certificateIndexed", out var paragraph))
            {
                if (!request.Indexed || string.IsNullOrWhiteSpace(paragraph.GetString())) continue;
                output["insert"] = paragraph.GetString();
                operations.Add(output);
                operations.Add(new JsonObject { ["insert"] = "\n" });
                continue;
            }
            if (insert.ValueKind == JsonValueKind.Object && insert.TryGetProperty("certificateGender", out var variants))
            {
                var key = request.Gender is "male" or "female" ? request.Gender : "neutral";
                var text = variants.GetProperty(key).GetString();
                if (string.IsNullOrEmpty(text)) continue;
                output["insert"] = text;
            }
            operations.Add(output);
        }

        return JsonSerializer.SerializeToElement(operations);
    }
}
