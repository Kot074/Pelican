using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Email;

namespace Pelican.Proxy.PelicanData;

internal static class RefundNotificationContent
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly (PaperReceiptField Field, Func<ConferenceRefund, string> Read)[] Definitions =
    [
        (new("refundNumber", "Номер возврата", "refund"), item => item.Number),
        (new("refundKind", "Характер возврата", "refund"), item => item.Kind),
        (new("refundDispatchDate", "Дата отправления", "refund", "date"), item => Date(item.DispatchDate)),
        (new("refundDate", "Дата возврата", "refund", "date"), item => Date(item.RefundDate)),
        (new("refundAmount", "Сумма возврата", "refund", "number"), item => item.Amount?.ToString("F2", Russian) ?? ""),
        (new("refundReason", "Причина возврата", "refund"), item => item.OtherReason ?? item.Reason),
        (new("refundNpi", "НПИ", "refund"), item => item.Npi ?? "")
    ];

    internal static IReadOnlyList<PaperReceiptField> Fields { get; } = Definitions.Select(item => item.Field).ToArray();

    private const string DefaultOperations = """
        [
          {"insert":"Здравствуйте!\n\nСообщаем, что оформлен возврат № "},
          {"insert":{"paperField":"refundNumber"}},
          {"insert":" по конференции «"},
          {"insert":{"paperField":"conference"}},
          {"insert":"».\nХарактер возврата: "},
          {"insert":{"paperField":"refundKind"}},
          {"insert":"\nПричина возврата: "},
          {"insert":{"paperField":"refundReason"}},
          {"insert":"\n"}
        ]
        """;

    internal static async Task<EmailTemplateContent> LoadAsync(PelicanDataDbContext database, CancellationToken ct)
    {
        var operations = await database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(item => item.Id == PaperReceiptTemplate.RefundNotificationId)
            .Select(item => item.Operations).SingleOrDefaultAsync(ct);
        return EmailTemplateContent.Read(operations ?? DefaultOperations);
    }

    internal static IReadOnlyDictionary<string, string> Resolve(ConferenceRefund refund,
        IReadOnlyDictionary<string, string> paperFields)
    {
        var fields = new Dictionary<string, string>(paperFields);
        foreach (var (field, read) in Definitions)
            fields.Add(field.Key, read(refund));
        return fields;
    }

    private static string Date(DateTime? date) => date?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";
}
