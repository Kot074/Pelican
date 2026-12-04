using System.Globalization;
using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

public sealed record CertificateRequest(string? Gender, string? Number, DateOnly Date, int ReleaseMonth,
    int ReleaseYear, bool Indexed, string? OutgoingNumber = null);

internal static class CertificateContent
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    internal static IReadOnlyList<PaperReceiptField> Fields { get; } =
    [
        new("certificateNumber", "Номер конференции", "paper"),
        new("certificateOutgoingNumber", "Исх. номер", "paper"),
        new("certificateDate", "Дата конференции", "paper", "date"),
        new("certificateRelease", "Выход сборника запланирован на", "paper", "month"),
        new("certificateGenderValue", "Пол автора (Мужской / Женский)", "author", "choice", ["Мужской", "Женский"]),
        new("certificateIndexedValue", "Индексация в РИНЦ (Да / Нет)", "paper", "checkbox", ["Да", "Нет"])
    ];

    internal static bool IsValid(CertificateRequest request) =>
        request.Gender is null or "" or "male" or "female" &&
        request.Number is { Length: >= 1 and <= 100 } number && !string.IsNullOrWhiteSpace(number) &&
        number.All(character => character is >= ' ' and <= '~') &&
        request.Date != default && request.ReleaseMonth is >= 1 and <= 12 &&
        request.ReleaseYear is >= 1 and <= 9999 &&
        (request.OutgoingNumber is null || request.OutgoingNumber.Length <= 150 && !request.OutgoingNumber.Any(char.IsControl));

    internal static JsonElement Render(JsonElement template, IReadOnlyDictionary<string, string> fields,
        CertificateRequest request)
    {
        var values = new Dictionary<string, string>(fields)
        {
            ["certificateNumber"] = request.Number!.Trim(),
            ["certificateOutgoingNumber"] = request.OutgoingNumber?.Trim() ?? "",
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
        return PaperReceiptContent.Render(template, values);
    }
}
