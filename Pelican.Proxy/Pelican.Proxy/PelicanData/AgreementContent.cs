using System.Globalization;
using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

public sealed record AgreementRequest(string? ConferenceNumber, int Copies, int ReleaseMonth, int ReleaseYear);

internal static class AgreementContent
{
    internal static IReadOnlyList<PaperReceiptField> Fields { get; } =
    [
        new("agreementConferenceNumber", "Номер конференции", "paper"),
        new("agreementCopies", "Кол-во экземпляров", "paper", "number"),
        new("agreementRelease", "Выход сборника запланирован на", "paper", "month")
    ];

    internal static bool IsValid(AgreementRequest request) =>
        request.ConferenceNumber is { Length: >= 1 and <= 100 } number &&
        !string.IsNullOrWhiteSpace(number) && !number.Any(char.IsControl) &&
        request.Copies > 0 && request.ReleaseMonth is >= 1 and <= 12 && request.ReleaseYear is >= 1 and <= 9999;

    internal static JsonElement Render(JsonElement template, IReadOnlyDictionary<string, string> fields,
        AgreementRequest request)
    {
        var values = new Dictionary<string, string>(fields)
        {
            ["agreementConferenceNumber"] = request.ConferenceNumber!.Trim(),
            ["agreementCopies"] = request.Copies.ToString(CultureInfo.InvariantCulture),
            ["agreementRelease"] = new DateOnly(request.ReleaseYear, request.ReleaseMonth, 1)
                .ToString("MMMM yyyy 'года'", CultureInfo.GetCultureInfo("ru-RU"))
        };
        return PaperReceiptContent.Render(template, values);
    }
}
