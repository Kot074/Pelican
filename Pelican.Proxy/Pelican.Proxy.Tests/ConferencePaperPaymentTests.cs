using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using Pelican.Proxy.Email;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferencePaperPaymentTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PaymentQueuesLetterOnceAndDeliveryCanRetryAfterCommit(bool attachFile)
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
        var originalOperations = template.Operations;
        var file = new EmailTemplateAttachment("Оплата.bin", Data: [0, 1, 255]);
        if (attachFile)
            template.Operations = new EmailTemplateContent(PaperReceiptContent.ReadTemplate(originalOperations), [file]).Write();

        database.AddRange(conference, author, paper);
        await database.SaveChangesAsync();
        var admin = Controller(database, "Admin");
        var reader = Controller(database, "User");
        var sender = new CapturingSender();
        var pdf = new PaperReceiptPdf(NullLogger<PaperReceiptPdf>.Instance);
        var ct = CancellationToken.None;

        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await reader.MarkPaid(conference.Id, paper.Id, ct)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await reader.CancelPayment(conference.Id, paper.Id, ct)).StatusCode);
        Assert.IsType<NotFoundResult>(await admin.MarkPaid(conference.Id, Guid.NewGuid(), ct));
        Assert.IsType<UnprocessableEntityObjectResult>(await admin.MarkPaid(conference.Id, paper.Id, ct));
        Assert.Empty(await database.Set<PaymentNotification>().ToListAsync());

        database.Add(template);
        await database.SaveChangesAsync();
        var payment = ReadPayment(await admin.MarkPaid(conference.Id, paper.Id, ct));
        Assert.True(payment.NotificationQueued);
        var date = Assert.IsType<DateTime>(payment.PaidAt);
        Assert.Equal(DateTimeKind.Utc, date.Kind);
        Assert.Equal(date, await database.Set<ConferencePaper>().Select(item => item.PaidAt).SingleAsync());
        Assert.Equal(new PaperPayment(date), ReadPayment(await admin.MarkPaid(conference.Id, paper.Id, ct)));
        Assert.Single(await database.Set<PaymentNotification>().ToListAsync());
        Assert.Equal(0, sender.Count);
        Assert.Null(database.Database.CurrentTransaction);

        template.Operations = originalOperations;
        await database.SaveChangesAsync();

        sender.Uncertain = true;
        Assert.True(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));
        Assert.False(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));
        Assert.Equal(9999, (await database.Set<PaymentNotification>().Select(item => item.AvailableAt).SingleAsync()).Year);
        await database.Set<PaymentNotification>()
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.AvailableAt, DateTime.UtcNow.AddSeconds(-1)));
        sender.Uncertain = false;
        sender.Fail = true;
        Assert.True(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));
        Assert.Equal(date, await database.Set<ConferencePaper>().Select(item => item.PaidAt).SingleAsync());
        Assert.False(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));
        await database.Set<PaymentNotification>()
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.AvailableAt, DateTime.UtcNow.AddSeconds(-1)));
        sender.Fail = false;
        Assert.True(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));
        Assert.False(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));
        Assert.Equal("author@example.com", sender.Recipient);
        Assert.Equal("Уведомление об оплате", sender.Subject);
        MimeEntity? letter = sender.Body;
        if (attachFile)
        {
            var mixed = Assert.IsType<Multipart>(sender.Body);
            var attachment = Assert.IsType<MimePart>(mixed[1]);
            Assert.Equal(file.Name, attachment.FileName);
            using var bytes = new MemoryStream();
            Assert.IsAssignableFrom<IMimeContent>(attachment.Content).DecodeTo(bytes);
            Assert.Equal(file.Data, bytes.ToArray());
            letter = mixed[0];
        }
        var body = Assert.IsType<TextPart>(letter);
        Assert.Contains("<strong>", body.Text);
        Assert.Contains("Проверка оплаты", body.Text);
        Assert.Contains(date.AddHours(3).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), body.Text);
        Assert.Equal(new PaperPayment(date), ReadPayment(await admin.MarkPaid(conference.Id, paper.Id, ct)));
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

        database.ChangeTracker.Clear();
        Assert.True(ReadPayment(await admin.MarkPaid(conference.Id, paper.Id, ct)).NotificationQueued);
        Assert.Null(ReadPayment(await admin.CancelPayment(conference.Id, paper.Id, ct)).PaidAt);
        Assert.False(await PaymentNotificationWorker.ProcessNextAsync(database, sender, NullLogger.Instance, ct, pdf));

        await database.Set<ConferenceEntity>().ExecuteUpdateAsync(update => update.SetProperty(item => item.Archived, true));
        database.ChangeTracker.Clear();
        Assert.IsType<ConflictObjectResult>(await admin.MarkPaid(conference.Id, paper.Id, ct));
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
        public bool Uncertain { get; set; }
        public int Count { get; private set; }
        public string? Recipient { get; private set; }
        public string? Subject { get; private set; }
        public MimeEntity? Body { get; private set; }

        public Task SendAsync(string recipient, string subject, MimeEntity body, CancellationToken cancellationToken)
        {
            if (Uncertain) throw new EmailDeliveryUncertainException();
            if (Fail) throw new EmailDeliveryException("SMTP отклонил отправку.");
            Count++;
            Recipient = recipient;
            Subject = subject;
            Body = body;
            return Task.CompletedTask;
        }
    }
}
