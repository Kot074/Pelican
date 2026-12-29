using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Pelican.Proxy.PelicanData;
using Pelican.Proxy.Email;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferenceRefundTests
{
    [Fact]
    public async Task PapersDistinguishMissingRefundsFromRefundsWithoutAmounts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options);
        await database.Database.EnsureCreatedAsync();
        var conference = new ConferenceEntity { Id = Guid.NewGuid() };
        var details = JsonSerializer.Serialize(new PaperDetails("Доклад", null, 1, "", [],
            new() { ["payment2"] = 100m }, false), JsonSerializerOptions.Web);
        var papers = Enumerable.Range(1, 4).Select(number => new ConferencePaper
        {
            Id = Guid.NewGuid(),
            ConferenceId = conference.Id,
            IncomingNumber = number.ToString(),
            ReceivedAt = new DateTime(2026, 12, number),
            Details = details
        }).ToArray();
        database.Add(conference);
        database.AddRange(papers);
        database.AddRange(
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = papers[1].Id },
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = papers[2].Id, Amount = 100m },
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = papers[3].Id, Amount = 60.01m },
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = papers[3].Id, Amount = 40m });
        await database.SaveChangesAsync();

        var result = Assert.IsType<OkObjectResult>(await new ConferenceDataController(database).Papers(conference.Id, default));
        var rows = JsonSerializer.SerializeToElement(result.Value, JsonSerializerOptions.Web).EnumerateArray().ToArray();
        Assert.Equal(papers.Reverse().Select(paper => paper.Id), rows.Select(row => row.GetProperty("id").GetGuid()));
        Assert.Equal(new[] { true, true, true, false }, rows.Select(row => row.GetProperty("hasPartialRefund").GetBoolean()));
        Assert.Equal(new[] { true, false, false, false }, rows.Select(row => row.GetProperty("refundsExceedTotal").GetBoolean()));
    }

    [Fact]
    public void PaperRefundTotalTranslatesToOneMySqlAggregate()
    {
        using var database = new PelicanDataDbContext(new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused").Options);
        var sql = ConferenceDataController.PapersWithRefundTotal(database, Guid.NewGuid()).ToQueryString();

        Assert.Equal(2, sql.Split("pelican_conferences_refunds").Length);
        Assert.Contains("SUM(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("EXISTS", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RefundsCannotExceedPaperTotalOnCreateOrUpdate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection)
                .AddInterceptors(new SqliteRefundCounterInterceptor()).Options);
        await database.Database.EnsureCreatedAsync();
        await database.Database.ExecuteSqlRawAsync("""
            CREATE TABLE pelican_conferences_refund_counter (Id INTEGER PRIMARY KEY, LastNumber TEXT NOT NULL);
            INSERT INTO pelican_conferences_refund_counter (Id, LastNumber) VALUES (1, '12');
            """);
        var conference = new ConferenceEntity { Id = Guid.NewGuid() };
        var author = new ConsumerEntity { Id = Guid.NewGuid(), Email = "author@example.com" };
        var paper = new ConferencePaper
        {
            Id = Guid.NewGuid(), ConferenceId = conference.Id, AuthorId = author.Id,
            Details = JsonSerializer.Serialize(new PaperDetails("Доклад", null, 2, "", [],
                new() { ["payment2"] = 45m, ["certificate"] = 10m }, false), JsonSerializerOptions.Web)
        };
        database.AddRange(conference, author, paper,
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = paper.Id, Amount = 60m },
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = paper.Id },
            new ConferenceRefund { Id = Guid.NewGuid(), PaperId = Guid.NewGuid(), Amount = 100m });
        await database.SaveChangesAsync();
        var controller = new ConferenceRefundController(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "test"))
                }
            }
        };
        var input = new ConferenceRefundInput(["Справка"], null, null, 40.01m,
            "Истек срок хранения", null, null, null);

        Assert.IsType<UnprocessableEntityObjectResult>(
            await controller.Create(conference.Id, paper.Id, input, default));
        Assert.Equal(2, await database.Set<ConferenceRefund>().CountAsync(refund => refund.PaperId == paper.Id));

        var result = Assert.IsType<ObjectResult>(
            await controller.Create(conference.Id, paper.Id, input with { Amount = 40m }, default));
        Assert.Equal(201, result.StatusCode);
        var saved = Assert.IsType<ConferenceRefund>(result.Value);
        Assert.Equal("13", saved.Number);
        var notification = await database.Set<PaymentNotification>().SingleAsync();
        Assert.Equal(paper.Id, notification.PaperId);
        Assert.Equal(saved.Id, notification.RefundId);
        Assert.Equal(author.Email, notification.Recipient);
        var email = EmailTemplateContent.Read(notification.Operations);
        var text = string.Concat(email.Operations.EnumerateArray().Select(op => op.GetProperty("insert").GetString()));
        Assert.Contains("возврат № 13", text);
        Assert.Contains(input.Reason, text);
        Assert.IsType<UnprocessableEntityObjectResult>(await controller.Update(saved.Id, input, default));
        Assert.Equal(40m, await database.Set<ConferenceRefund>().Where(refund => refund.Id == saved.Id)
            .Select(refund => refund.Amount).SingleAsync());
        Assert.IsType<NoContentResult>(await controller.Update(saved.Id, input with { Amount = 39m }, default));
        Assert.Equal(1, await database.Set<PaymentNotification>().CountAsync());

        database.Add(new PaperReceiptTemplate
        {
            Id = PaperReceiptTemplate.RefundNotificationId,
            Operations = """[{"insert":"Возврат отправления от "},{"insert":{"paperField":"refundDispatchDate"}}]"""
        });
        await database.SaveChangesAsync();

        var second = Assert.IsType<ObjectResult>(await controller.Create(conference.Id, paper.Id,
            input with { Amount = 1m, DispatchDate = new DateOnly(2026, 12, 24) }, default));
        Assert.Equal(201, second.StatusCode);
        var secondId = Assert.IsType<ConferenceRefund>(second.Value).Id;
        var secondNotification = await database.Set<PaymentNotification>().SingleAsync(item => item.RefundId == secondId);
        var secondEmail = EmailTemplateContent.Read(secondNotification.Operations);
        Assert.Equal("Возврат отправления от 24.12.2026",
            string.Concat(secondEmail.Operations.EnumerateArray().Select(op => op.GetProperty("insert").GetString())));
    }

    [Fact]
    public async Task RegistrySortsFilteredRefundsByNumericNumberDescending()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options);
        await database.Database.EnsureCreatedAsync();
        var numbers = new[] { "9", "10", "0012", "", "old-15", "9999999999999999999999999999999999999999", "200" };
        database.AddRange(numbers.Select((number, index) => new ConferenceRefund
        {
            Id = Guid.NewGuid(),
            Number = number,
            LastName = number == "200" ? "Петров" : "Иванов",
            RegistrationDate = new DateTime(2026, 12, 10 - index)
        }));
        await database.SaveChangesAsync();

        var filter = new ConferenceRefundFilter("Иванов", null, null, null, null);
        var rows = await new ConferenceRefundController(database).ReadRegistryAsync(filter, default);

        Assert.Equal(new[] { numbers[5], "0012", "10", "9", "", "old-15" }, rows.Select(row => row.Number));
    }

    [Fact]
    public async Task RegistryClassifiesAndFiltersRefundsByLinkedSource()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options);
        await database.Database.EnsureCreatedAsync();

        var conference = new ConferenceEntity { Id = Guid.NewGuid(), Name = "Общее название" };
        var edition = new ConferenceEntity
        {
            Id = Guid.NewGuid(), Name = conference.Name, Kind = ConferenceKinds.ElectronicEdition
        };
        var conferencePaper = new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = conference.Id };
        var editionPaper = new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = edition.Id };
        database.AddRange(conference, edition, conferencePaper, editionPaper);
        var date = new DateOnly(2026, 12, 2);
        var paperIds = new[] { conferencePaper.Id, editionPaper.Id, Guid.NewGuid(), editionPaper.Id };
        database.AddRange(paperIds.Select((paperId, index) => new ConferenceRefund
        {
            Id = Guid.NewGuid(),
            Number = (index + 1).ToString(),
            PaperId = paperId,
            Conference = conference.Name,
            RegistrationDate = date.AddDays(index == 3 ? 1 : 0).ToDateTime(TimeOnly.MinValue)
        }));
        await database.SaveChangesAsync();

        var controller = new ConferenceRefundController(database);
        var filter = new ConferenceRefundFilter("название", date, date, null, null);
        var rows = await controller.ReadRegistryAsync(filter, default);
        Assert.Equal(new[] { "other", ConferenceKinds.ElectronicEdition, ConferenceKinds.Conference },
            rows.Select(row => row.SourceKind));
        foreach (var row in rows)
        {
            var filtered = await controller.ReadRegistryAsync(filter with { SourceKind = row.SourceKind }, default);
            Assert.Equal(row.Id, Assert.Single(filtered).Id);
        }

        Assert.False((filter with { SourceKind = "unknown" }).IsValid);
    }

    [Fact]
    public void FilterCombinesNameTermsAndInclusiveDateBounds()
    {
        var date = new DateOnly(2026, 12, 2);
        var filter = new ConferenceRefundFilter("Иванов Пеликан", date, date, date, date);
        var matching = new ConferenceRefund
        {
            LastName = "Иванов", Conference = "Пеликан", RegistrationDate = date.ToDateTime(TimeOnly.MinValue),
            RefundDate = date.ToDateTime(TimeOnly.MinValue)
        };
        var wrongConference = new ConferenceRefund
        {
            LastName = matching.LastName, Conference = "Другой", RegistrationDate = matching.RegistrationDate,
            RefundDate = matching.RefundDate
        };
        var missingDate = new ConferenceRefund
        {
            LastName = matching.LastName, Conference = matching.Conference, RegistrationDate = matching.RegistrationDate
        };

        Assert.True(filter.IsValid);
        Assert.Same(matching, Assert.Single(filter.Apply(new[] { matching, wrongConference, missingDate }.AsQueryable())));
        Assert.False((filter with { RegistrationFrom = date.AddDays(1) }).IsValid);
    }

    [Fact]
    public void FilterTranslatesToMySql()
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused").Options;
        using var database = new PelicanDataDbContext(options);
        var date = new DateOnly(2026, 12, 2);
        var filter = new ConferenceRefundFilter("Иванов", date, date, date, date, ConferenceKinds.ElectronicEdition);
        var sql = new ConferenceRefundController(database).ReadRegistryQuery(filter).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);

        Assert.Contains("pelican_conferences_refunds", sql);
        Assert.Contains("RegistrationDate", sql);
        Assert.Contains("RefundDate", sql);
        Assert.Contains("LastName", sql);
    }

    [Fact]
    public async Task NonAdminCannotReadExportOrDeleteRegistryEntries()
    {
        using var database = new PelicanDataDbContext(new DbContextOptionsBuilder<PelicanDataDbContext>().Options);
        var controller = new ConferenceRefundController(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "User")], "test"))
                }
            }
        };
        var filter = new ConferenceRefundFilter(null, null, null, null, null);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.List(filter, default)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.Export(filter, default)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.Delete(Guid.NewGuid(), default)).StatusCode);
    }

    [Fact]
    public async Task AdminDeletesOnlyTheRequestedRefundAndCanRetry()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options);
        await database.Database.EnsureCreatedAsync();
        var target = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = Guid.NewGuid() };
        var remaining = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = target.PaperId };
        database.AddRange(target, remaining);
        await database.SaveChangesAsync();
        var controller = new ConferenceRefundController(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "test"))
                }
            }
        };

        Assert.IsType<NoContentResult>(await controller.Delete(target.Id, default));
        Assert.IsType<NoContentResult>(await controller.Delete(target.Id, default));
        Assert.Equal(remaining.Id, await database.Set<ConferenceRefund>().Select(item => item.Id).SingleAsync());
    }

    private sealed class SqliteRefundCounterInterceptor : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            const string counterQuery = "SELECT LastNumber FROM pelican_conferences_refund_counter WHERE Id = 1";
            // SQLite does not support MySQL's row-lock syntax. This fixture uses a single connection.
            if (command.CommandText.TrimEnd() == counterQuery + " FOR UPDATE")
                command.CommandText = counterQuery;

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
