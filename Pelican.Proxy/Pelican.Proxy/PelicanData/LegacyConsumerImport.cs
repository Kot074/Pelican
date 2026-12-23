using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Pelican.Consumers.Contracts;

namespace Pelican.Proxy.PelicanData;

internal sealed record LegacyConsumerMapping(int SourceId, Guid ConsumerId);

internal static class LegacyConsumerImport
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args is not (["--preview"] or ["--apply"]))
        {
            Console.Error.WriteLine("Укажите --preview или --apply.");
            return 2;
        }

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        try
        {
            await RunCoreAsync(args[0] == "--apply", cancellation.Token);
            return 0;
        }
        catch (Exception exception)
        {
            // Connection errors can contain credentials or customer data.
            Console.Error.WriteLine($"Импорт прерван ({exception.GetType().Name}).");
            return 1;
        }
    }

    private static async Task RunCoreAsync(bool apply, CancellationToken cancellationToken)
    {
        var source = Environment.GetEnvironmentVariable("PELICAN_LEGACY_SQLSERVER")
            ?? throw new InvalidOperationException();
        var target = Environment.GetEnvironmentVariable("ConnectionStrings__MySQL")
            ?? throw new InvalidOperationException();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseMySQL(target).Options);
        var mappings = database.Set<LegacyConsumerMapping>();
        var migrationIds = await database.Database.GetAppliedMigrationsAsync(cancellationToken);
        var mappingAvailable = migrationIds.Any(id => id.EndsWith("_AddLegacyConsumerMapping", StringComparison.Ordinal));
        if (apply && !mappingAvailable)
        {
            Console.Error.WriteLine("Перед записью примените миграцию AddLegacyConsumerMapping.");
            throw new InvalidOperationException();
        }

        var imported = mappingAvailable
            ? await mappings.Select(mapping => mapping.SourceId).ToHashSetAsync(cancellationToken)
            : new HashSet<int>();

        await using var connection = new SqlConnection(source);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT schet, fam, ima, otch, ucst, uczv, rab, dolg, strana, ind,
                   obl, gorod, ulic, dom, kv, em, tel, mob
            FROM dbo.uch ORDER BY schet
            """;
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        var total = 0;
        var ready = 0;
        var saved = 0;
        var skipped = 0;
        var rejected = 0;
        while (await rows.ReadAsync(cancellationToken))
        {
            total++;
            var key = rows.GetInt32(0);
            if (imported.Contains(key))
            {
                skipped++;
                continue;
            }

            string? ReadText(int ordinal) => rows.IsDBNull(ordinal) ? null : rows.GetString(ordinal).Trim();
            var card = new ConsumerCard
            {
                LastName = ReadText(1), FirstName = ReadText(2), Patronymic = ReadText(3),
                AcademicDegree = ReadText(4), AcademicTitle = ReadText(5),
                Workplace = ReadText(6), Position = ReadText(7), Country = ReadText(8),
                PostalCode = ReadText(9), Region = ReadText(10), City = ReadText(11),
                Street = ReadText(12), HouseNumber = ReadText(13), ApartmentNumber = ReadText(14),
                Email = ReadText(15), Phones = SelectPhones(ReadText(16), ReadText(17))
            };
            var invalidFields = Validate(card);
            if (invalidFields.Length != 0)
            {
                rejected++;
                Console.WriteLine(JsonSerializer.Serialize(new { sourceId = key, invalidFields }));
                continue;
            }

            if (!apply)
            {
                ready++;
                continue;
            }

            var entity = new ConsumerEntity { Id = Guid.NewGuid() };
            ConsumerDataController.Apply(entity, card);
            database.Add(entity);
            mappings.Add(new LegacyConsumerMapping(key, entity.Id));
            await database.SaveChangesAsync(cancellationToken);
            database.ChangeTracker.Clear();
            saved++;
        }

        Console.WriteLine(JsonSerializer.Serialize(new { total, ready, saved, skipped, rejected }));
    }

    internal static List<string> SelectPhones(string? tel, string? mob) =>
        new[] { tel?.Trim(), mob?.Trim() }
            .OfType<string>()
            .Where(number => number.Length is > 0 and <= 64)
            .DistinctBy(number => string.Concat(number.Where(character =>
                !char.IsWhiteSpace(character) && character is not ('(' or ')' or '-'))))
            .ToList();

    internal static string[] Validate(ConsumerCard card)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(card, new ValidationContext(card), errors, validateAllProperties: true);
        return errors.SelectMany(error => error.MemberNames)
            .Concat(card.Validate(new ValidationContext(card)).SelectMany(error => error.MemberNames))
            .Concat(string.IsNullOrWhiteSpace(card.Email) ? [nameof(card.Email)] : Array.Empty<string>())
            .Concat(card.Phones is not { Count: > 0 } ? [nameof(card.Phones)] : Array.Empty<string>())
            .Concat(string.IsNullOrWhiteSpace(card.Patronymic) ? [nameof(card.Patronymic)] : Array.Empty<string>())
            .Distinct()
            .ToArray();
    }
}
