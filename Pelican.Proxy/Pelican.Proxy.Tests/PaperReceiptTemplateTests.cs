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

public sealed class PaperReceiptTemplateTests
{
    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR5sAAAAASUVORK5CYII=";

    [Theory]
    [InlineData("payment2")]
    [InlineData("certificate")]
    [InlineData("diploma")]
    [InlineData("shipping")]
    [InlineData("program")]
    [InlineData("digital")]
    [InlineData("contest")]
    [InlineData("coauthorParticipation")]
    [InlineData("medal")]
    [InlineData("agreement")]
    [InlineData("sms")]
    public void CostFieldLabelsStartWithCost(string key)
    {
        var field = Assert.Single(PaperReceiptFields.Catalog, field => field.Key == key);
        Assert.StartsWith("Стоимость ", field.Label, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TemplateIsSharedBetweenAdministratorsAndRequiresAdmin()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Доклад принят","attributes":{"bold":true}},{"insert":"\n"}]
            """);
        var document = new PaperReceiptTemplateDocument(operations);
        var ct = CancellationToken.None;

        var unauthorized = Controller(database, "User");
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await unauthorized.Get(ct)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await unauthorized.Save(document, ct)).StatusCode);

        var editor = Controller(database, "Admin");
        var empty = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Equal(0, empty.Operations.GetArrayLength());
        Assert.Equal(0, empty.DocumentOperations!.Value.GetArrayLength());
        Assert.Contains(empty.Fields!, field => field.Key == "author" && field.Label == "Автор");
        Assert.IsType<NoContentResult>(await editor.Save(document, ct));

        await using var otherSession = new PelicanDataDbContext(options);
        var reader = Controller(otherSession, "Admin");
        var loaded = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await reader.Get(ct)).Value);
        Assert.True(JsonElement.DeepEquals(operations, loaded.Operations));
    }

    [Theory]
    [InlineData("""[{"insert":{"image":"https://example.com/image.png"}}]""")]
    [InlineData("""[{"insert":{"image":"data:image/svg+xml;base64,PHN2Zy8+"}}]""")]
    [InlineData("""[{"insert":{"image":"data:image/png;base64,PHN2Zy8+"}}]""")]
    [InlineData("""[{"insert":{"paperField":"unknown"}}]""")]
    [InlineData("""[{"insert":"Текст","attributes":{"font":"unknown"}}]""")]
    [InlineData("""[{"insert":"Текст","attributes":{"size":"18px"}}]""")]
    [InlineData("""[{"insert":"Текст","attributes":{"color":"unsupported"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"tableBorder":"unsupported"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableColumnWidth":"0px"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableRowHeight":"4097px"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableColumnWidth":120}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"tableRowHeight":"50px"}}]""")]
    [InlineData("""[{"insert":"Текст","attributes":{"table":"row-1","tableColumnWidth":"120px"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableAlignment":"justify"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"tableAlignment":"center"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableVerticalAlign":"center"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableColSpan":2}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"table":"row-1","tableRowSpan":"1000"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"tableRowSpan":"2"}}]""")]
    [InlineData("""[{"insert":{"pageBreak":true}}]""")]
    [InlineData("""[{"insert":{"lineBreak":false}}]""")]
    [InlineData("""[{"insert":{"lineBreak":true,"extra":true}}]""")]
    [InlineData("""[{"delete":1}]""")]
    [InlineData("""[{"insert":"Текст","attributes":true}]""")]
    [InlineData("""[{"insert":"Текст","attributes":{"firstLineIndent":"1"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"firstLineIndent":"2"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"cellFirstLineIndent":"1"}}]""")]
    [InlineData("""[{"insert":"\n","attributes":{"paragraphFirstLineIndent":"1"}}]""")]
    public async Task SaveRejectsUnsupportedOperations(string json)
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite("Data Source=:memory:").Options;
        await using var database = new PelicanDataDbContext(options);
        var controller = Controller(database, "Admin");
        var document = new PaperReceiptTemplateDocument(JsonSerializer.Deserialize<JsonElement>(json));

        Assert.IsType<BadRequestObjectResult>(await controller.Save(document, CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RendersLineBreaksInsideOneTableCell(bool document)
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"First"},{"insert":{"lineBreak":true}},{"insert":"Second"},{"insert":{"lineBreak":true}},
             {"insert":"\n","attributes":{"table":"row-1"}},{"insert":"Neighbor"},
             {"insert":"\n","attributes":{"table":"row-1"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = document ? PaperReceiptPdf.CreateHtml(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains(">First<br>Second<br><br></td>", html);
        Assert.Contains(">Neighbor</td>", html);
        Assert.Equal(2, html.Split("<td", StringSplitOptions.None).Length - 1);
        Assert.Equal(1, html.Split("<tr", StringSplitOptions.None).Length - 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RendersParagraphAlignmentAndListsInOneCell(bool document)
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Justified"},{"insert":{"lineBreak":true},"attributes":{"paragraphAlign":"justify"}},
             {"insert":"First"},{"insert":{"lineBreak":true},"attributes":{"paragraphList":"ordered"}},
             {"insert":"Second"},{"insert":{"lineBreak":true},"attributes":{"paragraphList":"ordered"}},
             {"insert":"Bullet"},{"insert":{"lineBreak":true},"attributes":{"paragraphList":"bullet"}},
             {"insert":"Last"},{"insert":"\n","attributes":{"table":"row-1","align":"right","cellAlign":"left"}},
             {"insert":"Neighbor"},{"insert":"\n","attributes":{"table":"row-1","cellList":"bullet"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = document ? PaperReceiptPdf.CreateHtml(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("text-align:justify;text-align-last:start;hyphens:auto;overflow-wrap:anywhere;\">Justified</p>", html);
        Assert.Contains("<ol><li style=\"white-space:pre-wrap;text-align:right;\">First</li>" +
            "<li style=\"white-space:pre-wrap;text-align:right;\">Second</li></ol>", html);
        Assert.Contains("<ul><li style=\"white-space:pre-wrap;text-align:right;\">Bullet</li></ul>", html);
        Assert.Contains("text-align:left;\">Last</p></td>", html);
        Assert.Contains("<ul><li style=\"white-space:pre-wrap;\">Neighbor</li></ul></td>", html);
        Assert.Equal(2, html.Split("<td", StringSplitOptions.None).Length - 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RendersFirstLineIndentOnlyOnFormattedParagraphs(bool document)
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"First"},{"insert":"\n","attributes":{"firstLineIndent":"1"}},
             {"insert":"Second\n"},
             {"insert":"Cell first"},{"insert":{"lineBreak":true},"attributes":{"paragraphFirstLineIndent":"1"}},
             {"insert":"Cell second"},{"insert":{"lineBreak":true}},
             {"insert":"Cell last"},{"insert":"\n","attributes":{"table":"row-1","cellFirstLineIndent":"1"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = document ? PaperReceiptPdf.CreateHtml(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("text-indent:1.5em;\">First</p>", html);
        Assert.Contains("white-space:pre-wrap;margin:0;\">Second</p>", html);
        Assert.Contains("text-indent:1.5em;\">Cell first</p>", html);
        Assert.Contains("white-space:pre-wrap;margin:0;\">Cell second</p>", html);
        Assert.Contains("text-indent:1.5em;\">Cell last</p>", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RendersMergedCellsAndVerticalAlignment(bool document)
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Merged"},{"insert":"\n","attributes":{"table":"row-1","tableColSpan":"2","tableRowSpan":"2","tableVerticalAlign":"bottom","tableColumnWidth":"80px"}},
             {"insert":"\n","attributes":{"table":"row-1","tableColumnWidth":"100px"}},
             {"insert":"Middle"},{"insert":"\n","attributes":{"table":"row-1","tableVerticalAlign":"middle"}},
             {"insert":"\n\n","attributes":{"table":"row-2"}},
             {"insert":"Neighbor"},{"insert":"\n","attributes":{"table":"row-2"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = document ? PaperReceiptPdf.CreateHtml(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("<td colspan=\"2\" rowspan=\"2\"", html);
        Assert.Contains("vertical-align:bottom;border:1px solid #000;width:180px;\">Merged</td>", html);
        Assert.Contains("vertical-align:middle;border:1px solid #000;\">Middle</td>", html);
        Assert.Contains("vertical-align:top;border:1px solid #000;\">Neighbor</td>", html);
        Assert.Equal(3, html.Split("<td", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public async Task GeneratesDocumentForSavedPaperAndPreservesTheTemplate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var conference = new ConferenceEntity { Id = Guid.NewGuid(), Name = "Научная конференция", Archived = true };
        var author = new ConsumerEntity { Id = Guid.NewGuid(), Email = "author@example.com" };
        var coauthor = new ConsumerEntity { Id = Guid.NewGuid(), LastName = "Иванова", FirstName = "Анна", Email = "coauthor@example.com" };
        var paper = new ConferencePaper
        {
            Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "42", AuthorId = author.Id,
            AuthorName = "  Иванов  Иван Иванович ",
            Details = JsonSerializer.Serialize(new PaperDetails("Исследование <A>", null, 2, "", [coauthor.Id],
                new() { ["payment2"] = 15.5m, ["certificate"] = 20m }, false), JsonSerializerOptions.Web)
        };
        database.AddRange(conference, author, coauthor, paper);
        await database.SaveChangesAsync();
        var operations = JsonSerializer.Deserialize<JsonElement>($$$"""
            [ {"insert":{"paperField":"title"},"attributes":{"bold":true,"font":"times","size":"18pt","color":"#1234ab"}},
              {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent","tableColumnWidth":"180px","tableRowHeight":"60px","tableAlignment":"center","align":"right"}},
              {"insert":{"paperField":"coauthors"}}, {"insert":{"paperField":"section"}},
              {"insert":{"paperField":"total"}}, {"insert":"\n","attributes":{"table":"row-001","tableBorder":"dashed","tableRowHeight":"60px"}},
              {"insert":{"paperField":"authorShort"}}, {"insert":"\n"},
              {"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"240","height":"90"}}, {"insert":"\n","attributes":{"header":2}} ]
            """);
        var ct = CancellationToken.None;
        var editor = Controller(database, "Admin");
        Assert.IsType<NoContentResult>(await editor.Save(new(operations), ct));
        var pdfOperations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Подтверждение\n"},{"insert":{"pageBreak":true}},{"insert":{"paperField":"authorShort"}},{"insert":"\n"}]
            """);
        var pdfUpdate = JsonSerializer.Deserialize<PaperReceiptTemplateDocument>(
            $$"""{"documentOperations":{{pdfOperations.GetRawText()}}}""", JsonSerializerOptions.Web)!;
        var viewer = Controller(database, "User");
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await viewer.Save(pdfUpdate, ct)).StatusCode);
        Assert.IsType<NoContentResult>(await editor.Save(pdfUpdate, ct));
        Assert.IsType<BadRequestObjectResult>(await editor.Save(new(DocumentOperations:
            JsonSerializer.Deserialize<JsonElement>("""[{"insert":{"pageBreak":false}}]""")), ct));
        Assert.IsType<NotFoundResult>(await viewer.Generate(Guid.NewGuid(), paper.Id, ct));
        Assert.IsType<NotFoundResult>(await viewer.GenerateDocument(Guid.NewGuid(), paper.Id, ct));
        var pdfResponse = Assert.IsType<OkObjectResult>(await viewer.GenerateDocument(conference.Id, paper.Id, ct));
        var pdf = Assert.IsType<PaperReceiptTemplateDocument>(pdfResponse.Value);
        var expectedPdf = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Подтверждение\n"},{"insert":{"pageBreak":true}},{"insert":"Иванов И.И."},{"insert":"\n"}]
            """);
        Assert.True(JsonElement.DeepEquals(expectedPdf, pdf.Operations));
        Assert.Null(pdf.Revision);

        var result = Assert.IsType<OkObjectResult>(await viewer.Generate(conference.Id, paper.Id, ct));
        var document = Assert.IsType<PaperReceiptTemplateDocument>(result.Value);
        Assert.Null(document.Fields);
        Assert.True(JsonElement.DeepEquals(expectedPdf, document.DocumentOperations!.Value));
        var expected = JsonSerializer.Deserialize<JsonElement>($$$"""
            [ {"insert":"Исследование <A>","attributes":{"bold":true,"font":"times","size":"18pt","color":"#1234ab"}},
              {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent","tableColumnWidth":"180px","tableRowHeight":"60px","tableAlignment":"center","align":"right"}}, {"insert":"Иванова Анна"},
              {"insert":"51,00"}, {"insert":"\n","attributes":{"table":"row-001","tableBorder":"dashed","tableRowHeight":"60px"}},
              {"insert":"Иванов И.И."}, {"insert":"\n"},
              {"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"240","height":"90"}}, {"insert":"\n"} ]
            """);
        Assert.True(JsonElement.DeepEquals(expected, document.Operations));
        var reloaded = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Contains(reloaded.Fields!, field => field.Key == "authorShort" && field.Label == "Автор (инициалы)");
        Assert.True(JsonElement.DeepEquals(operations, reloaded.Operations));
        Assert.True(JsonElement.DeepEquals(pdfOperations, reloaded.DocumentOperations!.Value));

        var smtp = new CapturingSender();
        var renderer = new CapturingPdfRenderer();
        var send = new PaperReceiptSendRequest(document.Revision!);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await viewer.Send(conference.Id, paper.Id, send, smtp, renderer, ct)).StatusCode);
        Assert.IsType<ConflictObjectResult>(await editor.Send(conference.Id, paper.Id, new(new string('0', 64)), smtp, renderer, ct));

        Assert.IsType<NoContentResult>(await editor.Save(new(DocumentOperations: JsonSerializer.Deserialize<JsonElement>("[]")), ct));
        Assert.IsType<ConflictObjectResult>(await editor.Send(conference.Id, paper.Id, send, smtp, renderer, ct));
        var emptyPreview = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.Generate(conference.Id, paper.Id, ct)).Value);
        Assert.IsType<UnprocessableEntityObjectResult>(
            await editor.Send(conference.Id, paper.Id, new(emptyPreview.Revision!), smtp, renderer, ct));
        Assert.Null(renderer.Operations);
        Assert.IsType<NoContentResult>(await editor.Save(pdfUpdate, ct));
        renderer.Fail = true;
        Assert.IsType<UnprocessableEntityObjectResult>(await editor.Send(conference.Id, paper.Id, send, smtp, renderer, ct));
        Assert.Null(smtp.Body);
        renderer.Fail = false;
        Assert.IsType<NoContentResult>(await editor.Send(conference.Id, paper.Id, send, smtp, renderer, ct));
        Assert.True(JsonElement.DeepEquals(expectedPdf, renderer.Operations!.Value));
        Assert.Equal("author@example.com", smtp.Recipient);
        var mixed = Assert.IsType<Multipart>(smtp.Body);
        Assert.Equal("mixed", mixed.ContentType.MediaSubtype);
        Assert.Equal(2, mixed.Count);
        var attachment = Assert.IsType<MimePart>(mixed[1]);
        Assert.Equal("application/pdf", attachment.ContentType.MimeType);
        Assert.Equal("Прием доклада.pdf", attachment.FileName);
        Assert.True(attachment.IsAttachment);
        using var decoded = new MemoryStream();
        Assert.IsAssignableFrom<IMimeContent>(attachment.Content).DecodeTo(decoded);
        Assert.Equal(CapturingPdfRenderer.Bytes, decoded.ToArray());
        var related = Assert.IsType<MultipartRelated>(mixed[0]);
        var html = Assert.IsType<TextPart>(related.Root).Text;
        Assert.DoesNotContain("Подтверждение", html);
        Assert.Contains("<table ", html);
        Assert.Contains("border-collapse:separate;border-spacing:0", html);
        Assert.Contains("border:1px solid transparent;width:180px;", html);
        Assert.Contains("border:1px dashed #000;height:60px;", html);
        Assert.Contains("width:180px;height:60px;", html);
        Assert.Contains("width:auto", html);
        Assert.Contains("cellpadding=\"0\" align=\"center\"", html);
        Assert.Contains("margin-left:auto;margin-right:auto", html);
        Assert.Contains("text-align:right", html);
        Assert.Contains("<strong>", html);
        Assert.Contains("&lt;A&gt;", html);
        Assert.Contains("font-size:18pt;color:#1234ab", html);
        Assert.Contains($"src=\"cid:{related[1].ContentId}\"", html);
        Assert.Contains("width=\"240\" height=\"90\"", html);

        smtp = new CapturingSender();
        author.Email = "";
        await database.SaveChangesAsync();
        Assert.IsType<UnprocessableEntityObjectResult>(await editor.Send(conference.Id, paper.Id, send, smtp, renderer, ct));
        Assert.Null(smtp.Body);

        paper.AuthorId = coauthor.Id;
        await database.SaveChangesAsync();
        Assert.IsType<ConflictObjectResult>(await editor.Send(conference.Id, paper.Id, send, smtp, renderer, ct));
        Assert.Null(smtp.Body);
    }

    [Fact]
    public void GeneratesPrintableHtmlWithPageBreaksAndSelfContainedImages()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>($$$"""
            [{"insert":"Страница 1 <текст>\n"},{"insert":{"pageBreak":true}},
             {"insert":{"image":"{{{Pixel}}}"}},{"insert":"Страница 2\n"}]
            """);
        var html = PaperReceiptPdf.CreateHtml(operations);
        Assert.Contains("Страница 1 &lt;текст&gt;</p><div class=\"page-break\"></div><p", html);
        Assert.Contains("break-after: page", html);
        Assert.Contains($"src=\"{Pixel}\"", html);
        Assert.Contains("Страница 2", html);
    }

    private sealed class CapturingPdfRenderer : IPaperReceiptPdf
    {
        internal static readonly byte[] Bytes = "%PDF-1.7\n"u8.ToArray();
        internal JsonElement? Operations { get; private set; }
        internal bool Fail { get; set; }

        public Task<byte[]> CreateAsync(JsonElement operations, CancellationToken cancellationToken)
        {
            if (Fail) throw new PaperReceiptPdfException(new InvalidOperationException());
            Operations = operations;
            return Task.FromResult(Bytes);
        }
    }

    [Fact]
    public void RendersListAndAlignmentAndOnlyIncludesSafeLinks()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [
              {"insert":"Первая строка","attributes":{"link":"javascript:alert(1)"}},
              {"insert":"\n","attributes":{"list":"ordered","align":"center"}},
              {"insert":"Вторая строка","attributes":{"link":"https://example.com/?a=1&b=2","underline":true}},
              {"insert":"\n","attributes":{"list":"ordered"}}
            ]
            """);

        var html = Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("<ol><li style=\"white-space:pre-wrap;text-align:center;\">", html);
        Assert.Contains("https://example.com/?a=1&amp;b=2", html);
        Assert.DoesNotContain("javascript:", html);
        Assert.Contains("</li></ol>", html);
    }

    private sealed class CapturingSender : IEmailSender
    {
        public string? Recipient { get; private set; }
        public MimeEntity? Body { get; private set; }

        public Task SendAsync(string recipient, string subject, MimeEntity body, CancellationToken cancellationToken)
        {
            Recipient = recipient;
            Body = body;
            return Task.CompletedTask;
        }
    }

    private static PaperReceiptTemplateController Controller(PelicanDataDbContext database, string role) =>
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
}
