using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

public sealed record PaperReceiptField(string Key, string Label);

internal static class PaperReceiptFields
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    private static readonly (PaperReceiptField Field, Func<Values, string> Read)[] Definitions =
    [
        (new("conference", "Конференция"), value => value.Conference),
        (new("incomingNumber", "Входящий номер"), value => value.Paper.IncomingNumber),
        (new("title", "Название доклада"), value => value.Details.Title),
        (new("section", "Секция"), value => value.Details.Section ?? ""),
        (new("author", "Автор"), value => value.Paper.AuthorName),
        (new("authorShort", "Автор (инициалы)"), value => ShortAuthor(value.Paper.AuthorName)),
        (new("authorLastName", "Фамилия автора"), value => value.Author?.LastName ?? ""),
        (new("authorFirstName", "Имя автора"), value => value.Author?.FirstName ?? ""),
        (new("authorPatronymic", "Отчество автора"), value => value.Author?.Patronymic ?? ""),
        (new("authorAcademicDegree", "Учёная степень автора"), value => value.Author?.AcademicDegree ?? ""),
        (new("authorAcademicTitle", "Учёное звание автора"), value => value.Author?.AcademicTitle ?? ""),
        (new("authorWorkplace", "Место работы автора"), value => value.Author?.Workplace ?? ""),
        (new("authorPosition", "Должность автора"), value => value.Author?.Position ?? ""),
        (new("authorCountry", "Страна автора"), value => value.Author?.Country ?? ""),
        (new("authorPostalCode", "Почтовый индекс автора"), value => value.Author?.PostalCode ?? ""),
        (new("authorRegion", "Регион автора"), value => value.Author?.Region ?? ""),
        (new("authorCity", "Город автора"), value => value.Author?.City ?? ""),
        (new("authorStreet", "Улица автора"), value => value.Author?.Street ?? ""),
        (new("authorHouseNumber", "Номер дома автора"), value => value.Author?.HouseNumber ?? ""),
        (new("authorApartmentNumber", "Номер квартиры автора"), value => value.Author?.ApartmentNumber ?? ""),
        (new("authorRecipient", "Получатель (карточка автора)"), value => value.Author?.Recipient ?? ""),
        (new("authorEmail", "E-mail автора"), value => value.Author?.Email ?? ""),
        (new("authorPrimaryPhone", "Основной телефон из карточки автора"), value =>
            value.Author is { } author ? value.AuthorPhones.ElementAtOrDefault(author.PrimaryPhoneIndex) ?? "" : ""),
        (new("authorPhones", "Все телефоны из карточки автора"), value => string.Join(", ", value.AuthorPhones)),
        (new("coauthors", "Соавторы"), value => value.Coauthors),
        (new("phone", "Телефон автора"), value => value.Details.Phone),
        (new("pages", "Количество страниц"), value => value.Details.Pages.ToString(Russian)),
        (new("processor", "Обработал"), value => value.Paper.ProcessorName),
        (new("receivedAt", "Дата приёма"), value => Date(value.Paper.ReceivedAt)),
        (new("registrationTime", "Время регистрации заявки"), value => RegistrationTime(value.Paper.ReceivedAt)),
        (new("paidAt", "Дата оплаты"), value => Date(value.Paper.PaidAt)),
        (new("noPrintedCopy", "Печатный вариант не требуется"), value => value.Details.NoPrintedCopy ? "Да" : "Нет"),
        (new("pageCost", "Стоимость страниц"), value => Money(value.Amounts.PageCost)),
        (new("total", "Итого"), value => Money(value.Amounts.Total)),
        (new("totalRubles", "Общая сумма"), value => RublesAndKopecks(value.Amounts.Total)),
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

    internal static bool Contains(string key) => Catalog.Any(field => field.Key == key);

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
        foreach (var field in await database.Set<SharedTemplateField>().AsNoTracking().ToListAsync(cancellationToken))
            result.Add(field.Key, field.Value);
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
        (new(key, $"Стоимость {labelSuffix}"), value => Money(value.Details.Costs.GetValueOrDefault(key)));

    private static string Date(DateTime? value) => value?.ToString("dd.MM.yyyy", Russian) ?? "";

    private static string Money(decimal value) => value.ToString("0.00", Russian);

    private static string RegistrationTime(DateTime receivedAt) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(receivedAt, DateTimeKind.Utc), Moscow)
            .ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    private static string RublesAndKopecks(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture).Replace(".", "руб. ") + "коп.";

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
