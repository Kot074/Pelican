using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Pelican.Proxy.Email;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferencePaperPaymentTests
{
    [Fact]
    public async Task PaymentSendsLetterOnceAndCanBeCleared()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var conference = new ConferenceEntity { Id = Guid.NewGuid() };
        var author = new ConsumerEntity { Id = Guid.NewGuid(), Email = "author@example.com" };
        var paper = new ConferencePaper
        {
            Id = Guid.NewGuid(), ConferenceId = conference.Id, AuthorId = author.Id,
            Details = JsonSerializer.Serialize(new PaperDetails("Проверка оплаты", null, 1, "", [], new(), false),
                JsonSerializerOptions.Web)
        };
        var template = new PaperReceiptTemplate
        {
            Id = PaperReceiptTemplate.PaymentNotificationId,
            Operations = """
                [{"insert":"Оплачен доклад: ","attributes":{"bold":true}},{"insert":{"paperField":"title"}},
                 {"insert":" "},{"insert":{"paperField":"paidAt"}},{"insert":"\n"}]
                """
        };
        database.AddRange(conference, author, paper);
        await database.SaveChangesAsync();
        var admin = Controller(database, "Admin");
        var reader = Controller(database, "User");
        var sender = new CapturingSender();
        var ct = CancellationToken.None;

        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await reader.MarkPaid(conference.Id, paper.Id, sender, ct)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await reader.CancelPayment(conference.Id, paper.Id, ct)).StatusCode);
        Assert.IsType<NotFoundResult>(await admin.MarkPaid(conference.Id, Guid.NewGuid(), sender, ct));
        Assert.IsType<UnprocessableEntityObjectResult>(await admin.MarkPaid(conference.Id, paper.Id, sender, ct));
        Assert.Equal(0, sender.Count);

        database.Add(template);
        await database.SaveChangesAsync();
        sender.Fail = true;
        Assert.IsType<UnprocessableEntityObjectResult>(await admin.MarkPaid(conference.Id, paper.Id, sender, ct));
        database.ChangeTracker.Clear();
        Assert.Null(await database.Set<ConferencePaper>().Select(item => item.PaidAt).SingleAsync());

        sender.Fail = false;
        var payment = ReadPayment(await admin.MarkPaid(conference.Id, paper.Id, sender, ct));
        var date = Assert.IsType<DateTime>(payment.PaidAt);
        Assert.Equal(DateTimeKind.Utc, date.Kind);
        Assert.Equal(date, await database.Set<ConferencePaper>().Select(item => item.PaidAt).SingleAsync());
        Assert.Equal("author@example.com", sender.Recipient);
        Assert.Equal("Уведомление об оплате", sender.Subject);
        var body = Assert.IsType<TextPart>(sender.Body);
        Assert.Contains("<strong>", body.Text);
        Assert.Contains("Проверка оплаты", body.Text);
        Assert.Contains(date.AddHours(3).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), body.Text);
        Assert.Equal(payment, ReadPayment(await admin.MarkPaid(conference.Id, paper.Id, sender, ct)));
        Assert.Equal(1, sender.Count);

        var firstRefund = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = paper.Id };
        var secondRefund = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = paper.Id };
        var unrelatedRefund = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = Guid.NewGuid() };
        database.AddRange(firstRefund, secondRefund, unrelatedRefund);
        await database.SaveChangesAsync();

        Assert.Null(ReadPayment(await admin.CancelPayment(conference.Id, paper.Id, ct)).PaidAt);
        Assert.Null(await database.Set<ConferencePaper>().Select(item => item.PaidAt).SingleAsync());
        Assert.Null(ReadPayment(await admin.CancelPayment(conference.Id, paper.Id, ct)).PaidAt);
        Assert.Equal(unrelatedRefund.Id, await database.Set<ConferenceRefund>().Select(item => item.Id).SingleAsync());
        Assert.Equal(1, sender.Count);

        await database.Set<ConferenceEntity>().ExecuteUpdateAsync(update => update.SetProperty(item => item.Archived, true));
        database.ChangeTracker.Clear();
        Assert.IsType<ConflictObjectResult>(await admin.MarkPaid(conference.Id, paper.Id, sender, ct));
        Assert.IsType<ConflictObjectResult>(await admin.CancelPayment(conference.Id, paper.Id, ct));
    }

    private static PaperPayment ReadPayment(IActionResult result) =>
        Assert.IsType<PaperPayment>(Assert.IsType<OkObjectResult>(result).Value);

    private static ConferenceDataController Controller(PelicanDataDbContext database, string role) =>
        new(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test"))
                }
            }
        };

    private sealed class CapturingSender : IEmailSender
    {
        public bool Fail { get; set; }
        public int Count { get; private set; }
        public string? Recipient { get; private set; }
        public string? Subject { get; private set; }
        public MimeEntity? Body { get; private set; }

        public Task SendAsync(string recipient, string subject, MimeEntity body, CancellationToken cancellationToken)
        {
            if (Fail) throw new EmailDeliveryException("SMTP отклонил отправку.");
            Count++;
            Recipient = recipient;
            Subject = subject;
            Body = body;
            return Task.CompletedTask;
        }
    }
}
