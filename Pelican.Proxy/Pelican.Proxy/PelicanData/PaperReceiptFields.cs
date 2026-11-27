using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

public sealed record PaperReceiptField(string Key, string Label, string Group, string ValueType = "text",
    IReadOnlyList<string>? Options = null);

internal static class PaperReceiptFields
{
    internal const string Shared = "shared";
    private const string Paper = "paper";
    private const string Author = "author";
    private const string Payment = "payment";
    private const string LegacyTotalRubles = "totalRubles";

    private static readonly string[] Units =
        ["", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять"];
    private static readonly string[] Teens =
        ["десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать", "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать"];
    private static readonly string[] Tens =
        ["", "", "двадцать", "тридцать", "сорок", "пятьдесят", "шестьдесят", "семьдесят", "восемьдесят", "девяносто"];
    private static readonly string[] Hundreds =
        ["", "сто", "двести", "триста", "четыреста", "пятьсот", "шестьсот", "семьсот", "восемьсот", "девятьсот"];
    private static readonly (string One, string Few, string Many)[] Magnitudes =
    [
        ("рубль", "рубля", "рублей"),
        ("тысяча", "тысячи", "тысяч"),
        ("миллион", "миллиона", "миллионов"),
        ("миллиард", "миллиарда", "миллиардов"),
        ("триллион", "триллиона", "триллионов"),
        ("квадриллион", "квадриллиона", "квадриллионов"),
        ("квинтиллион", "квинтиллиона", "квинтиллионов"),
        ("секстиллион", "секстиллиона", "секстиллионов"),
        ("септиллион", "септиллиона", "септиллионов"),
        ("октиллион", "октиллиона", "октиллионов"),
    ];

    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    private static readonly (PaperReceiptField Field, Func<Values, string> Read)[] Definitions =
    [
        (new("conference", "Конференция", Paper), value => value.Conference),
        (new("currentDate", "Текущая дата", Shared, "date"), _ => Date(MoscowTime(DateTime.UtcNow))),
        (new("incomingNumber", "Входящий номер", Paper), value => value.Paper.IncomingNumber),
        (new("title", "Название доклада", Paper), value => value.Details.Title),
        (new("section", "Секция", Paper), value => value.Details.Section ?? ""),
        (new("author", "Автор", Author), value => value.Paper.AuthorName),
        (new("authorShort", "Автор (инициалы)", Author), value => ShortAuthor(value.Paper.AuthorName)),
        (new("authorLastName", "Фамилия автора", Author), value => value.Author?.LastName ?? ""),
        (new("authorFirstName", "Имя автора", Author), value => value.Author?.FirstName ?? ""),
        (new("authorPatronymic", "Отчество автора", Author), value => value.Author?.Patronymic ?? ""),
        (new("authorAcademicDegree", "Учёная степень автора", Author), value => value.Author?.AcademicDegree ?? ""),
        (new("authorAcademicTitle", "Учёное звание автора", Author), value => value.Author?.AcademicTitle ?? ""),
        (new("authorWorkplace", "Место работы автора", Author), value => value.Author?.Workplace ?? ""),
        (new("authorPosition", "Должность автора", Author), value => value.Author?.Position ?? ""),
        (new("authorCountry", "Страна автора", Author), value => value.Author?.Country ?? ""),
        (new("authorPostalCode", "Почтовый индекс автора", Author), value => value.Author?.PostalCode ?? ""),
        (new("authorRegion", "Регион автора", Author), value => value.Author?.Region ?? ""),
        (new("authorCity", "Город автора", Author), value => value.Author?.City ?? ""),
        (new("authorStreet", "Улица автора", Author), value => value.Author?.Street ?? ""),
        (new("authorHouseNumber", "Номер дома автора", Author), value => value.Author?.HouseNumber ?? ""),
        (new("authorApartmentNumber", "Номер квартиры автора", Author), value => value.Author?.ApartmentNumber ?? ""),
        (new("authorRecipient", "Получатель (карточка автора)", Author), value => value.Author?.Recipient ?? ""),
        (new("authorEmail", "E-mail автора", Author), value => value.Author?.Email ?? ""),
        (new("authorPrimaryPhone", "Основной телефон из карточки автора", Author), value =>
            value.Author is { } author ? value.AuthorPhones.ElementAtOrDefault(author.PrimaryPhoneIndex) ?? "" : ""),
        (new("authorPhones", "Все телефоны из карточки автора", Author), value => string.Join(", ", value.AuthorPhones)),
        (new("coauthors", "Соавторы", Author), value => value.Coauthors),
        (new("phone", "Телефон автора", Author), value => value.Details.Phone),
        (new("pages", "Количество страниц", Paper, "number"), value => value.Details.Pages.ToString(Russian)),
        (new("processor", "Обработал", Paper), value => value.Paper.ProcessorName),
        (new("receivedAt", "Дата приёма", Paper, "date"), value => Date(value.Paper.ReceivedAt)),
        (new("registrationTime", "Время регистрации заявки", Paper, "time"), value => RegistrationTime(value.Paper.ReceivedAt)),
        (new("paidAt", "Дата оплаты", Payment, "date"), value =>
            Date(value.Paper.PaidAt is { } date ? MoscowTime(date) : null)),
        (new("noPrintedCopy", "Печатный вариант не требуется", Payment, "checkbox", ["Да", "Нет"]), value => value.Details.NoPrintedCopy ? "Да" : "Нет"),
        (new("pageCost", "Стоимость страниц", Payment, "number"), value => Money(value.Amounts.PageCost)),
        (new("total", "Сумма", Payment, "number"), value => Money(value.Amounts.Total)),
        (new("totalInWords", "Сумма (прописью)", Payment), value => TotalInWords(value.Amounts.Total)),
        (new("totalWithText", "Сумма (с текстом)", Payment), value => TotalWithText(value.Amounts.Total)),
        Cost("payment2", "за страницу"),
        Cost("certificate", "справки"),
        Cost("diploma", "диплома"),
        Cost("shipping", "пересылки"),
        Cost("program", "программы"),
        Cost("digital", "электронной версии"),
        Cost("contest", "участия в конкурсах"),
        Cost("coauthorParticipation", "участия соавторов"),
        Cost("medal", "медали"),
        Cost("agreement", "аннотации/договора"),
        Cost("sms", "СМС")
    ];

    internal static IReadOnlyList<PaperReceiptField> Catalog { get; } = Definitions.Select(item => item.Field).ToArray();

    internal static bool Contains(string key) => key == LegacyTotalRubles || Catalog.Any(field => field.Key == key);

    internal static async Task<IReadOnlyDictionary<string, string>> Resolve(PelicanDataDbContext database,
        ConferencePaper paper, string conference, bool includeCoauthors, CancellationToken cancellationToken)
    {
        var details = JsonSerializer.Deserialize<PaperDetails>(paper.Details, JsonSerializerOptions.Web)!;
        var coauthors = includeCoauthors ? await ResolveCoauthors(database, details.Coauthors, cancellationToken) : "";
        var author = await database.Set<ConsumerEntity>().AsNoTracking().Include(card => card.Phones)
            .SingleOrDefaultAsync(card => card.Id == paper.AuthorId, cancellationToken);
        var authorPhones = author?.Phones.OrderBy(phone => phone.Id).Select(phone => phone.Number).ToArray() ?? [];
        var values = new Values(paper, conference, details, coauthors, ConferencePricing.Calculate(details.Costs, details.Pages),
            author, authorPhones);
        var result = Definitions.ToDictionary(item => item.Field.Key, item => item.Read(values));
        result.Add(LegacyTotalRubles,
            values.Amounts.Total.ToString("0.00", CultureInfo.InvariantCulture).Replace(".", "руб. ") + "коп.");
        foreach (var field in await database.Set<SharedTemplateField>().AsNoTracking().ToListAsync(cancellationToken))
        {
            result.Add(field.Key, field.Value);
            result.Add(field.LegacyKey, field.Value);
        }
        return result;
    }

    private static async Task<string> ResolveCoauthors(PelicanDataDbContext database, Guid[] coauthors,
        CancellationToken cancellationToken)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var batch in coauthors.Chunk(100))
        {
            var cards = await ConferenceRules.SelectParticipants(database.Set<ConsumerEntity>().AsNoTracking(), batch)
                .Select(card => new { card.Id, card.LastName, card.FirstName, card.Patronymic })
                .ToListAsync(cancellationToken);
            foreach (var card in cards)
            {
                names[card.Id] = string.Join(" ", new[] { card.LastName, card.FirstName, card.Patronymic }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
            }
        }

        return string.Join(", ", coauthors.Where(names.ContainsKey).Select(id => names[id]));
    }

    private static (PaperReceiptField, Func<Values, string>) Cost(string key, string labelSuffix) =>
        (new(key, $"Стоимость {labelSuffix}", Payment, "number"), value => Money(value.Details.Costs.GetValueOrDefault(key)));

    private static string Date(DateTime? value) => value?.ToString("dd.MM.yyyy", Russian) ?? "";

    private static string Money(decimal value) => value.ToString("0.00", Russian);

    private static string RegistrationTime(DateTime receivedAt) =>
        MoscowTime(receivedAt).ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    private static DateTime MoscowTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Moscow);

    private static string TotalWithText(decimal value)
    {
        var parts = Money(value).Split(',');
        return $"{parts[0]} руб. {parts[1]} коп.";
    }

    private static string TotalInWords(decimal value)
    {
        var parts = Money(Math.Abs(value)).Split(',');
        var rubles = decimal.Truncate(Math.Abs(value));
        var groups = new Stack<string>();
        if (rubles == 0) groups.Push("ноль");

        for (var magnitude = 0; rubles > 0; magnitude++, rubles = decimal.Truncate(rubles / 1000))
        {
            var group = (int)(rubles % 1000);
            if (group == 0) continue;

            var lastTwo = group % 100;
            var lastDigit = group % 10;
            var units = magnitude == 1
                ? lastDigit switch { 1 => "одна", 2 => "две", _ => Units[lastDigit] }
                : Units[lastDigit];
            var words = lastTwo is >= 10 and <= 19
                ? new[] { Hundreds[group / 100], Teens[lastTwo - 10] }
                : new[] { Hundreds[group / 100], Tens[lastTwo / 10], units };
            var groupWords = string.Join(" ", words.Where(word => word.Length > 0));
            groups.Push(magnitude == 0 ? groupWords : $"{groupWords} {Decline(group, Magnitudes[magnitude])}");
        }

        var ending = Decline((int)(decimal.Truncate(Math.Abs(value)) % 1000), Magnitudes[0]);
        var amount = $"{(value < 0 ? "минус " : "")}{string.Join(" ", groups)} {ending} {parts[1]} коп.";
        return char.ToUpper(amount[0], Russian) + amount[1..];
    }

    private static string Decline(int number, (string One, string Few, string Many) forms) =>
        number % 100 is >= 11 and <= 14 ? forms.Many : (number % 10) switch
        {
            1 => forms.One,
            >= 2 and <= 4 => forms.Few,
            _ => forms.Many,
        };

    private static string ShortAuthor(string fullName)
    {
        var names = fullName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (names.Length < 2) return names.FirstOrDefault() ?? "";

        var initials = names.Skip(1).Take(2).Select(name => StringInfo.GetNextTextElement(name).ToUpper(Russian) + ".");
        return names[0] + " " + string.Concat(initials);
    }

    private sealed record Values(ConferencePaper Paper, string Conference, PaperDetails Details, string Coauthors,
        ConferenceAmounts Amounts, ConsumerEntity? Author, string[] AuthorPhones);
}
