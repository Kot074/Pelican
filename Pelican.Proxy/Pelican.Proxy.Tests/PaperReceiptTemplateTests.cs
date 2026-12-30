using System.IO.Compression;
using System.Security.Claims;
using System.Text.Json;
using System.Xml.Linq;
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
    [Theory]
    [InlineData(PaperPdfLayout.Certificate)]
    [InlineData(PaperPdfLayout.Agreement)]
    public void Exports_editable_word_document(PaperPdfLayout layout)
    {
        var operations = PaperReceiptContent.ReadTemplate($$$"""
            [{"insert":"Editable text","attributes":{"bold":true,"font":"verdana","size":"18pt"}},{"insert":"\n"},{"insert":"Справка\n"},
             {"insert":{"image":"{{{Pixel}}}"}},{"insert":"\n"}]
            """);
        var bytes = PaperReceiptWord.Create(operations, layout, CancellationToken.None);

        using var package = new ZipArchive(new MemoryStream(bytes));
        using var main = new StreamReader(package.GetEntry("word/document.xml")!.Open());
        using var content = new StreamReader(package.GetEntry("word/content.rtf")!.Open());
        Assert.Contains("""<w:matchSrc w:val="true"/>""", main.ReadToEnd());
        var rtf = content.ReadToEnd();
        Assert.StartsWith(@"{\rtf", rtf);
        Assert.Contains("Times New Roman;", rtf);
        var verdana = System.Text.RegularExpressions.Regex.Match(rtf, @"\\f(\d+)[^{}]* Verdana;");
        Assert.True(verdana.Success, rtf);
        Assert.Matches($@"\\f{verdana.Groups[1].Value}\b[^{{}}]*\\fs36\b[^{{}}]* Editable text", rtf);
        Assert.Contains(@"\u1057", rtf);
    }

    [Theory]
    [InlineData(PaperPdfLayout.Certificate, false, 567, 567, 567, 1134)]
    [InlineData(PaperPdfLayout.Agreement, false, 907, 907, 907, 907)]
    [InlineData(PaperPdfLayout.Certificate, true, 680, 1361, 1701, 1984)]
    [InlineData(PaperPdfLayout.Agreement, true, 680, 1361, 1701, 1984)]
    public void Exports_word_page_size_and_margins(PaperPdfLayout layout, bool custom,
        int top, int right, int bottom, int left)
    {
        var template = PaperReceiptContent.ReadTemplate(custom
            ? """[{"insert":{"pageMargins":{"top":12,"right":24,"bottom":30,"left":35}}},{"insert":"Text\n"}]"""
            : """[{"insert":"Text\n"}]""");
        var operations = PaperReceiptContent.Render(template, new Dictionary<string, string>());
        var bytes = PaperReceiptWord.Create(operations, layout, CancellationToken.None);

        using var package = new ZipArchive(new MemoryStream(bytes));
        using var main = package.GetEntry("word/document.xml")!.Open();
        var root = XDocument.Load(main).Root!;
        var w = root.Name.Namespace;
        var section = Assert.Single(root.Element(w + "body")!.Elements(w + "sectPr"));
        var size = Assert.Single(section.Elements(w + "pgSz"));
        var margins = Assert.Single(section.Elements(w + "pgMar"));
        Assert.Equal(11906, (int?)size.Attribute(w + "w"));
        Assert.Equal(16838, (int?)size.Attribute(w + "h"));
        Assert.Equal(top, (int?)margins.Attribute(w + "top"));
        Assert.Equal(right, (int?)margins.Attribute(w + "right"));
        Assert.Equal(bottom, (int?)margins.Attribute(w + "bottom"));
        Assert.Equal(left, (int?)margins.Attribute(w + "left"));
    }

    [Fact]
    public async Task Saves_page_margins_with_the_document_and_applies_them_when_rendering()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var editor = Controller(database, "Admin");
        var operations = PaperReceiptContent.ReadTemplate("""
            [{"insert":{"pageMargins":{"top":12,"right":24,"bottom":30,"left":35}}},{"insert":"Текст\n"}]
            """);
        var ct = CancellationToken.None;
        Assert.IsType<NoContentResult>(await editor.SaveAgreement(new(DocumentOperations: operations), ct));
        Assert.IsType<BadRequestObjectResult>(await editor.SavePaymentNotification(new(Operations: operations), ct));
        var saved = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.GetAgreement(ct)).Value);
        var rendered = PaperReceiptContent.Render(saved.DocumentOperations!.Value, new Dictionary<string, string>());
        var section = PaperReceiptPdf.CreateDocument(rendered).Sections[0];
        Assert.Equal(12, section.PageSetup.TopMargin.Millimeter, 3);
        Assert.Equal(24, section.PageSetup.RightMargin.Millimeter, 3);
        Assert.Equal(30, section.PageSetup.BottomMargin.Millimeter, 3);
        Assert.Equal(35, section.PageSetup.LeftMargin.Millimeter, 3);
        Assert.Single(section.Elements);
    }

    [Theory]
    [InlineData(PaperPdfLayout.Receipt, 178)]
    [InlineData(PaperPdfLayout.Certificate, 180)]
    public void Fits_wide_table_and_indented_image_within_print_area(PaperPdfLayout layout, double width)
    {
        var operations = PaperReceiptContent.ReadTemplate($$$"""
            [{"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"1000"}},{"insert":"\n","attributes":{"firstLineIndent":"1"}},
             {"insert":"A"},{"insert":"\n","attributes":{"table":"row-1","tableColumnWidth":"700px"}},
             {"insert":"{{{new string('W', 150)}}}"},{"insert":"\n","attributes":{"table":"row-1","tableColumnWidth":"350px"}}]
            """);
        var section = PaperReceiptPdf.CreateDocument(operations, layout: layout).Sections[0];
        Assert.Equal(width, section.PageSetup.PageWidth.Millimeter - section.PageSetup.LeftMargin.Millimeter -
            section.PageSetup.RightMargin.Millimeter, 3);
        var paragraph = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(section.Elements[0]);
        var image = Assert.IsType<MigraDoc.DocumentObjectModel.Shapes.Image>(paragraph.Elements[0]);
        Assert.Equal(width, image.Width.Millimeter + paragraph.Format.FirstLineIndent.Millimeter, 3);
        var table = Assert.IsType<MigraDoc.DocumentObjectModel.Tables.Table>(section.Elements[1]);
        Assert.Equal(0, table.Rows.LeftIndent.Millimeter);
        Assert.Equal(width * 2 / 3, table.Columns[0].Width.Millimeter, 3);
        Assert.Equal(width / 3, table.Columns[1].Width.Millimeter, 3);
        var cellParagraph = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(table.Rows[0].Cells[1].Elements[0]);
        var text = Assert.IsType<MigraDoc.DocumentObjectModel.FormattedText>(cellParagraph.Elements[0]);
        Assert.Contains(text.Elements, element => element is MigraDoc.DocumentObjectModel.Character
            { SymbolName: MigraDoc.DocumentObjectModel.SymbolName.LineBreak });
    }

    [Fact]
    public void Agreement_fields_are_scoped_to_its_template_and_render_request_values()
    {
        var request = new AgreementRequest(" IX-24 ", 3, 2, 2027);
        Assert.True(AgreementContent.IsValid(request));
        Assert.False(AgreementContent.IsValid(request with { Copies = 0 }));
        Assert.False(AgreementContent.IsValid(request with { ReleaseMonth = 13 }));
        Assert.False(AgreementContent.IsValid(request with { ConferenceNumber = " " }));

        var template = PaperReceiptContent.ReadTemplate("""
            [{"insert":{"paperField":"agreementConferenceNumber"}},{"insert":{"paperField":"agreementCopies"}},{"insert":{"paperField":"agreementRelease"}}]
            """);
        Assert.All(template.EnumerateArray(), operation =>
        {
            Assert.True(PaperReceiptContent.IsSupportedOperation(operation, agreement: true));
            Assert.False(PaperReceiptContent.IsSupportedOperation(operation, certificate: true));
            Assert.False(PaperReceiptContent.IsSupportedOperation(operation));
        });
        var rendered = AgreementContent.Render(template, new Dictionary<string, string>(), request);
        Assert.Equal(new[] { "IX-24", "3", "февраль 2027 года" },
            rendered.EnumerateArray().Select(operation => operation.GetProperty("insert").GetString()));
    }

    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR5sAAAAASUVORK5CYII=";

    [Fact]
    public async Task CertificateStoresOnlyTheDocumentAndProtectsReferencedSharedFields()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var ct = CancellationToken.None;
        var admin = Controller(database, "Admin");
        var user = Controller(database, "User");
        var directory = new SharedTemplateFieldsController(database) { ControllerContext = admin.ControllerContext };
        var field = Assert.IsType<SharedTemplateField>(
            Assert.IsType<OkObjectResult>(await directory.Create(new("Отдел", "Редакция"), ct)).Value);
        var empty = JsonSerializer.Deserialize<JsonElement>("[]");

        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await user.GetCertificate(ct)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await user.SaveCertificate(new(DocumentOperations: empty), ct)).StatusCode);
        var initial = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await admin.GetCertificate(ct)).Value);
        var original = Assert.IsType<JsonElement>(initial.DocumentOperations);
        foreach (var key in new[] { "author", "conference", "title" })
            Assert.True(PaperReceiptContent.UsesField(original, key));
        Assert.IsType<NoContentResult>(await admin.SaveCertificate(new(DocumentOperations: original), ct));
        Assert.IsType<BadRequestObjectResult>(await admin.SaveCertificate(new(empty), ct));

        var document = JsonSerializer.SerializeToElement(new object[]
        {
            new { insert = new { paperField = field.Key } },
            new { insert = new { pageBreak = true } }
        });
        Assert.IsType<NoContentResult>(await admin.SaveCertificate(new(DocumentOperations: document), ct));
        var saved = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await admin.GetCertificate(ct)).Value);
        Assert.True(JsonElement.DeepEquals(document, saved.DocumentOperations!.Value));
        var receipt = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await admin.Get(ct)).Value);
        Assert.Equal(0, receipt.DocumentOperations!.Value.GetArrayLength());
        Assert.IsType<ConflictObjectResult>(await directory.Delete(field.Id, ct));

        Assert.IsType<NoContentResult>(await admin.SaveCertificate(new(DocumentOperations: empty), ct));
        var cleared = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await admin.GetCertificate(ct)).Value);
        Assert.Equal(0, cleared.DocumentOperations!.Value.GetArrayLength());
        Assert.IsType<NoContentResult>(await directory.Delete(field.Id, ct));
    }


    [Fact]
    public async Task PaymentNotificationStoresOnlyTheLetterAndProtectsReferencedSharedFields()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var ct = CancellationToken.None;
        var editor = Controller(database, "Admin");
        var unauthorized = Controller(database, "User");
        var directory = new SharedTemplateFieldsController(database) { ControllerContext = editor.ControllerContext };
        var field = Assert.IsType<SharedTemplateField>(
            Assert.IsType<OkObjectResult>(await directory.Create(new("Отдел", "Редакция"), ct)).Value);
        var operations = JsonSerializer.SerializeToElement(new[] { new { insert = new { paperField = field.Key } } });
        var empty = JsonSerializer.Deserialize<JsonElement>("[]");

        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await unauthorized.GetPaymentNotification(ct)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await unauthorized.SavePaymentNotification(new(operations), ct)).StatusCode);
        var initial = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.GetPaymentNotification(ct)).Value);
        Assert.Equal(0, initial.Operations.GetArrayLength());
        Assert.Null(initial.DocumentOperations);
        Assert.Contains(initial.Fields!, f => f.Key == field.Key);

        Assert.IsType<NoContentResult>(await editor.SavePaymentNotification(new(operations), ct));
        Assert.IsType<BadRequestObjectResult>(await editor.SavePaymentNotification(new(empty, DocumentOperations: operations), ct));
        var saved = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.GetPaymentNotification(ct)).Value);
        Assert.Equal(operations.GetRawText(), saved.Operations.GetRawText());
        Assert.Null(saved.DocumentOperations);
        var receipt = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Equal(0, receipt.Operations.GetArrayLength());
        Assert.Equal(0, receipt.DocumentOperations!.Value.GetArrayLength());
        Assert.IsType<ConflictObjectResult>(await directory.Delete(field.Id, ct));
        Assert.IsType<NoContentResult>(await editor.SavePaymentNotification(new(empty), ct));
        Assert.IsType<NoContentResult>(await directory.Delete(field.Id, ct));
    }

    [Fact]
    public async Task EditionReceiptInheritsUnchangedDocumentAndSavesItsOwnLetter()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var editor = Controller(database, "Admin");
        var ct = CancellationToken.None;
        var conference = PaperReceiptContent.ReadTemplate("""[{"insert":"Доклад"}]""");
        var edition = PaperReceiptContent.ReadTemplate("""[{"insert":"Статья"}]""");
        var document = PaperReceiptContent.ReadTemplate("""[{"insert":"Документ"}]""");

        Assert.IsType<NoContentResult>(await editor.Save(new(conference, DocumentOperations: document), ct));
        Assert.Equal(conference.GetRawText(), Read(await editor.Get(ct, ConferenceKinds.ElectronicEdition)).Operations.GetRawText());

        Assert.IsType<NoContentResult>(await editor.Save(new(edition), ct, ConferenceKinds.ElectronicEdition));
        var saved = Read(await editor.Get(ct, ConferenceKinds.ElectronicEdition));
        Assert.Equal(edition.GetRawText(), saved.Operations.GetRawText());
        Assert.Equal(document.GetRawText(), saved.DocumentOperations!.Value.GetRawText());
        Assert.Equal(conference.GetRawText(), Read(await editor.Get(ct)).Operations.GetRawText());

        static PaperReceiptTemplateDocument Read(IActionResult result) =>
            Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task SharedFieldDeletionRequiresRemovingReferencesFromBothTemplates()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var ct = CancellationToken.None;
        var editor = Controller(database, "Admin");
        var directory = new SharedTemplateFieldsController(database) { ControllerContext = editor.ControllerContext };
        var created = Assert.IsType<OkObjectResult>(await directory.Create(new("Отдел", "Редакция"), ct));
        var field = Assert.IsType<SharedTemplateField>(created.Value);
        Assert.Equal("0001", field.Key);
        var second = Assert.IsType<SharedTemplateField>(
            Assert.IsType<OkObjectResult>(await directory.Create(new("Город", "Таганрог"), ct)).Value);
        Assert.Equal("0002", second.Key);

        var ops = JsonSerializer.SerializeToElement(new[] { new { insert = new { paperField = field.Key } } });
        var legacy = field.Id.ToString("N");
        var visibility = JsonSerializer.Serialize(new { field = legacy, @operator = "filled", value = "" });
        var legacyDocument = JsonSerializer.SerializeToElement(new object[]
        {
            new { insert = new { paperField = legacy } },
            new { insert = "Данные", attributes = new { templateVisibility = visibility } }
        });
        var empty = JsonSerializer.Deserialize<JsonElement>("[]");
        Assert.IsType<NoContentResult>(await editor.Save(new(ops, DocumentOperations: legacyDocument), ct));
        Assert.IsType<OkObjectResult>(await directory.Update(field.Id, new("Организатор", "Издательство"), ct));
        var loaded = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Contains(loaded.Fields!, f => f.Key == "0001" && f.Label == "Организатор" && f.Group == "shared");
        var normalized = loaded.DocumentOperations!.Value;
        Assert.Equal(field.Key, normalized[0].GetProperty("insert").GetProperty("paperField").GetString());
        Assert.True(PaperReceiptContent.UsesField(normalized, field.Key));
        Assert.False(PaperReceiptContent.UsesField(normalized, legacy));
        Assert.Contains(field.Key, normalized[1].GetProperty("attributes").GetProperty("templateVisibility").GetString());
        var conflict = Assert.IsType<ConflictObjectResult>(await directory.Delete(field.Id, ct));
        var message = JsonSerializer.SerializeToElement(conflict.Value).GetProperty("message").GetString();
        Assert.Contains("Сопроводительное письмо", message);
        Assert.Contains("Документ (PDF)", message);
        Assert.IsType<NoContentResult>(await editor.Save(new(empty), ct));
        Assert.IsType<ConflictObjectResult>(await directory.Delete(field.Id, ct));
        Assert.IsType<NoContentResult>(await editor.Save(new(DocumentOperations: empty), ct));
        Assert.IsType<NoContentResult>(await directory.Delete(field.Id, ct));
        Assert.IsType<BadRequestObjectResult>(await editor.Save(new(ops), ct));
    }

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
        Assert.Equal("payment", field.Group);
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

        var html = document ? PaperReceiptEmail.RenderDocument(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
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

        var html = document ? PaperReceiptEmail.RenderDocument(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("text-align:justify;text-align-last:start;hyphens:auto;overflow-wrap:anywhere;\">Justified</p>", html);
        Assert.Contains("<ol><li style=\"white-space:pre-wrap;text-align:right;\">First</li>" +
            "<li style=\"white-space:pre-wrap;text-align:right;\">Second</li></ol>", html);
        Assert.Contains("<ul><li style=\"white-space:pre-wrap;text-align:right;\">Bullet</li></ul>", html);
        Assert.Contains("text-align:left;\">Last</p></td>", html);
        Assert.Contains("<ul><li style=\"white-space:pre-wrap;\">Neighbor</li></ul></td>", html);
        Assert.Equal(2, html.Split("<td", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void RendersFirstLineIndentOnlyOnFormattedParagraphs()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"First"},{"insert":"\n","attributes":{"firstLineIndent":"1"}},
             {"insert":"Second\n"},
             {"insert":"Cell first"},{"insert":{"lineBreak":true},"attributes":{"paragraphFirstLineIndent":"1"}},
             {"insert":"Cell second"},{"insert":{"lineBreak":true}},
             {"insert":"Cell last"},{"insert":"\n","attributes":{"table":"row-1","cellFirstLineIndent":"1"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("text-indent:1.5em;\">First</p>", html);
        Assert.Contains("white-space:pre-wrap;margin:0;\">Second</p>", html);
        Assert.Contains("text-indent:1.5em;\">Cell first</p>", html);
        Assert.Contains("white-space:pre-wrap;margin:0;\">Cell second</p>", html);
        Assert.Contains("text-indent:1.5em;\">Cell last</p>", html);

        var document = PaperReceiptPdf.CreateDocument(operations);
        var elements = document.Sections[0].Elements;
        var table = Assert.IsType<MigraDoc.DocumentObjectModel.Tables.Table>(elements[2]);
        var cell = table.Rows[0].Cells[0];
        AssertIndent(elements[0], 18);
        AssertIndent(elements[1], 0);
        AssertIndent(cell.Elements[0], 18);
        AssertIndent(cell.Elements[1], 0);
        AssertIndent(cell.Elements[2], 18);

        static void AssertIndent(object element, double points)
        {
            var paragraph = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(element);
            Assert.Equal(points, paragraph.Format.FirstLineIndent.Point);
        }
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

        var html = document ? PaperReceiptEmail.RenderDocument(operations) : Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("<td colspan=\"2\" rowspan=\"2\"", html);
        Assert.Contains("vertical-align:bottom;border:1px solid #000;width:180px;\">Merged</td>", html);
        Assert.Contains("vertical-align:middle;border:1px solid #000;\">Middle</td>", html);
        Assert.Contains("vertical-align:top;border:1px solid #000;\">Neighbor</td>", html);
        Assert.Equal(3, html.Split("<td", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public async Task BothTemplatesUseCurrentAuthorCardFields()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var conference = new ConferenceEntity { Id = Guid.NewGuid(), Name = "Конференция" };
        var author = new ConsumerEntity
        {
            Id = Guid.NewGuid(), LastName = "Иванова", FirstName = "Анна", AcademicDegree = "к. т. н.",
            AcademicTitle = "доцент", Workplace = "Институт", Position = "Инженер", Country = "Россия",
            PostalCode = "190000", Region = "Ленинградская область", City = "Санкт-Петербург",
            Street = "Садовая", HouseNumber = "10", ApartmentNumber = "15", Recipient = "А. Иванова",
            Email = "old@example.com", PrimaryPhoneIndex = 1,
            Phones = [new() { Id = 2, Number = "222" }, new() { Id = 1, Number = "111" }]
        };
        var paper = new ConferencePaper
        {
            Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "1", AuthorId = author.Id,
            AuthorName = "Сохранённое имя",
            Details = JsonSerializer.Serialize(new PaperDetails("Доклад", null, 1, "333", [], new(), false),
                JsonSerializerOptions.Web)
        };
        database.AddRange(conference, author, paper);
        await database.SaveChangesAsync();
        var expected = new Dictionary<string, string>
        {
            ["authorLastName"] = "Иванова", ["authorFirstName"] = "Анна", ["authorPatronymic"] = "",
            ["authorAcademicDegree"] = "к. т. н.", ["authorAcademicTitle"] = "доцент",
            ["authorWorkplace"] = "Институт", ["authorPosition"] = "Инженер", ["authorCountry"] = "Россия",
            ["authorPostalCode"] = "190000", ["authorRegion"] = "Ленинградская область",
            ["authorCity"] = "Санкт-Петербург", ["authorStreet"] = "Садовая", ["authorHouseNumber"] = "10",
            ["authorApartmentNumber"] = "15", ["authorRecipient"] = "А. Иванова",
            ["authorEmail"] = "current@example.com", ["authorPrimaryPhone"] = "222",
            ["authorPhones"] = "111, 222", ["phone"] = "333"
        };
        var ct = CancellationToken.None;
        var editor = Controller(database, "Admin");
        var template = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.All(expected.Keys, key => Assert.Contains(template.Fields!, field => field.Key == key));
        var operations = JsonSerializer.SerializeToElement(expected.Keys.Select(key => new { insert = new { paperField = key } }));
        Assert.IsType<NoContentResult>(await editor.Save(new(operations, DocumentOperations: operations), ct));

        author.Email = expected["authorEmail"];
        await database.SaveChangesAsync(ct);
        var preview = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.Generate(conference.Id, paper.Id, ct)).Value);
        var rendered = JsonSerializer.SerializeToElement(expected.Values.Where(value => value.Length > 0)
            .Select(value => new { insert = value }));
        Assert.True(JsonElement.DeepEquals(rendered, preview.Operations));
        Assert.True(JsonElement.DeepEquals(rendered, preview.DocumentOperations!.Value));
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
            ReceivedAt = new DateTime(2026, 11, 22, 23, 34, 56, DateTimeKind.Utc),
            Details = JsonSerializer.Serialize(new PaperDetails("Исследование <A>", null, 2, "", [coauthor.Id],
                new() { ["payment2"] = 15.5m, ["certificate"] = 20.05m }, false), JsonSerializerOptions.Web)
        };
        database.AddRange(conference, author, coauthor, paper);
        await database.SaveChangesAsync();
        var operations = JsonSerializer.Deserialize<JsonElement>($$$"""
            [ {"insert":{"paperField":"title"},"attributes":{"bold":true,"font":"times","size":"18pt","color":"#1234ab"}},
              {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent","tableColumnWidth":"180px","tableRowHeight":"60px","tableAlignment":"center","align":"right"}},
              {"insert":{"paperField":"coauthors"}}, {"insert":{"paperField":"section"}},
              {"insert":{"paperField":"total"}}, {"insert":"\n","attributes":{"table":"row-001","tableBorder":"dashed","tableRowHeight":"60px"}},
              {"insert":{"paperField":"authorShort"}}, {"insert":"\n"},
              {"insert":{"paperField":"totalRubles"}},{"insert":{"paperField":"receivedAt"}},{"insert":{"paperField":"registrationTime"}},{"insert":"\n"},
              {"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"240","height":"90"}}, {"insert":"\n","attributes":{"header":2}} ]
            """);
        var ct = CancellationToken.None;
        var editor = Controller(database, "Admin");
        Assert.IsType<NoContentResult>(await editor.Save(new(operations), ct));
        var pdfOperations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Подтверждение\n"},{"insert":{"pageBreak":true}},{"insert":{"paperField":"authorShort"}},{"insert":"\n"},{"insert":{"paperField":"totalRubles"}},{"insert":{"paperField":"totalInWords"}},{"insert":{"paperField":"totalWithText"}},{"insert":{"paperField":"registrationTime"}},{"insert":"\n"}]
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
            [{"insert":"Подтверждение\n"},{"insert":{"pageBreak":true}},{"insert":"Иванов И.И."},{"insert":"\n"},{"insert":"51руб. 05коп."},{"insert":"Пятьдесят один рубль 05 коп."},{"insert":"51 руб. 05 коп."},{"insert":"02:34:56"},{"insert":"\n"}]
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
              {"insert":"51,05"}, {"insert":"\n","attributes":{"table":"row-001","tableBorder":"dashed","tableRowHeight":"60px"}},
              {"insert":"Иванов И.И."}, {"insert":"\n"},
              {"insert":"51руб. 05коп."},{"insert":"22.11.2026"},{"insert":"02:34:56"},{"insert":"\n"},
              {"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"240","height":"90"}}, {"insert":"\n"} ]
            """);
        Assert.True(JsonElement.DeepEquals(expected, document.Operations));
        var reloaded = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Contains(reloaded.Fields!, field => field.Key == "authorShort" && field.Label == "Автор (инициалы)" && field.Group == "author");
        Assert.Contains(reloaded.Fields!, field => field is { Key: "total", Label: "Сумма", Group: "payment", ValueType: "number" });
        Assert.Contains(reloaded.Fields!, field => field is { Key: "totalInWords", Label: "Сумма (прописью)", Group: "payment" });
        Assert.Contains(reloaded.Fields!, field => field is { Key: "totalWithText", Label: "Сумма (с текстом)", Group: "payment" });
        Assert.DoesNotContain(reloaded.Fields!, field => field.Key == "totalRubles" || field.Label == "Итого");
        Assert.Contains(reloaded.Fields!, field => field.Key == "registrationTime" && field.Label == "Время регистрации заявки" && field.Group == "paper");
        Assert.Contains(reloaded.Fields!, field => field is
            { Key: "currentDate", Label: "Текущая дата", Group: "shared", ValueType: "date" });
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

        author.Email = "author@example.com";
        paper.AuthorId = author.Id;
        await database.SaveChangesAsync();
        var files = new EmailTemplateAttachment[]
        {
            new("Памятка.pdf", pdfOperations),
            new("Приложение", Data: [0, 1, 255], OriginalName: "Данные.png"),
        };
        Assert.IsType<NoContentResult>(await editor.Save(new(Attachments: files, LegacyDocumentRemoved: true), ct));
        var withFiles = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Equal(files.Select(file => file.Name), withFiles.Attachments!.Select(file => file.Name));
        Assert.Equal(files[1].Data, withFiles.Attachments![1].Data);
        Assert.Equal("Данные.png", withFiles.Attachments[1].OriginalName);
        Assert.IsType<ConflictObjectResult>(await editor.Send(conference.Id, paper.Id, send, smtp, renderer, ct));
        var filesPreview = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await editor.Generate(conference.Id, paper.Id, ct)).Value);
        Assert.True(filesPreview.LegacyDocumentRemoved);
        var previewAttachments = Assert.IsAssignableFrom<IReadOnlyList<EmailTemplateAttachment>>(filesPreview.Attachments);
        Assert.True(JsonElement.DeepEquals(expectedPdf, previewAttachments[0].Operations!.Value));
        Assert.Equal(files[1].Data, previewAttachments[1].Data);
        Assert.IsType<NoContentResult>(
            await editor.Send(conference.Id, paper.Id, new(filesPreview.Revision!), smtp, renderer, ct));
        var mixedFiles = Assert.IsType<Multipart>(smtp.Body);
        Assert.Equal(3, mixedFiles.Count);
        Assert.Equal("Памятка.pdf", Assert.IsType<MimePart>(mixedFiles[1]).FileName);
        var localFile = Assert.IsType<MimePart>(mixedFiles[2]);
        Assert.Equal("Приложение", localFile.FileName);
        Assert.Equal("image/png", localFile.ContentType.MimeType);
        using var localBytes = new MemoryStream();
        Assert.IsAssignableFrom<IMimeContent>(localFile.Content).DecodeTo(localBytes);
        Assert.Equal(files[1].Data, localBytes.ToArray());
        Assert.IsType<NoContentResult>(
            await editor.Save(new(Attachments: [], LegacyDocumentRemoved: false), ct));

        var dateOperations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":{"paperField":"currentDate"}},{"insert":"\n"}]
            """);
        Assert.IsType<NoContentResult>(await editor.Save(new(dateOperations, DocumentOperations: dateOperations), ct));
        var moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
        var before = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, moscow);
        var dated = Assert.IsType<PaperReceiptTemplateDocument>(
            Assert.IsType<OkObjectResult>(await viewer.Generate(conference.Id, paper.Id, ct)).Value);
        var after = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, moscow);
        var currentDate = dated.Operations[0].GetProperty("insert").GetString();
        Assert.Contains(currentDate, new[] { before.ToString("dd.MM.yyyy"), after.ToString("dd.MM.yyyy") });
        Assert.Equal(currentDate, dated.DocumentOperations!.Value[0].GetProperty("insert").GetString());

        var certificate = PaperReceiptContent.ReadTemplate("""
            [{"insert":"Исходящий номер "},{"insert":{"paperField":"certificateOutgoingNumber"}},{"insert":"\n"}]
            """);
        Assert.IsType<NoContentResult>(await editor.SaveCertificate(new(DocumentOperations: certificate), ct));
        var parameters = new CertificateRequest("", "A-25", new DateOnly(2026, 11, 24), 12, 2026, false, "Исх-17");
        var capturedCertificate = new CapturingPdfRenderer();
        Assert.IsType<FileContentResult>(
            await viewer.GenerateCertificatePdf(conference.Id, paper.Id, parameters, capturedCertificate, ct));
        Assert.Equal(PaperPdfLayout.Certificate, capturedCertificate.Layout);

        var pdfGenerator = new PaperReceiptPdf(Microsoft.Extensions.Logging.Abstractions.NullLogger<PaperReceiptPdf>.Instance);
        var file = Assert.IsType<FileContentResult>(
            await viewer.GenerateCertificatePdf(conference.Id, paper.Id, parameters, pdfGenerator, ct));
        Assert.Equal("application/pdf", file.ContentType);
        using var certificateStream = new MemoryStream(file.FileContents);
        using var certificatePdf = PdfSharp.Pdf.IO.PdfReader.Open(certificateStream);
        Assert.Equal(1, certificatePdf.PageCount);

        var template = await database.Set<PaperReceiptTemplate>().FindAsync(PaperReceiptTemplate.SharedId);
        database.Remove(template!);
        await database.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<PelicanDataConflictException>(
            () => viewer.Generate(conference.Id, paper.Id, ct));
        Assert.Equal("Общий шаблон уведомления отсутствует.", error.Message);
        Assert.IsType<NotFoundResult>(await viewer.Generate(Guid.NewGuid(), paper.Id, ct));
    }

    [Fact]
    public async Task GeneratesPdfWithPageBreakAndEmbeddedImage()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>($$$"""
            [{"insert":"Страница 1 <текст>\n"},{"insert":{"pageBreak":true}},
             {"insert":{"image":"{{{Pixel}}}"}},{"insert":"Страница 2\n"}]
            """);
        var renderer = new PaperReceiptPdf(Microsoft.Extensions.Logging.Abstractions.NullLogger<PaperReceiptPdf>.Instance);
        var bytes = await renderer.CreateAsync(operations, CancellationToken.None);
        using var stream = new MemoryStream(bytes);
        using var pdf = PdfSharp.Pdf.IO.PdfReader.Open(stream);
        Assert.Equal(2, pdf.PageCount);
    }

    [Theory]
    [InlineData("times")]
    [InlineData("arial")]
    [InlineData("georgia")]
    [InlineData("verdana")]
    [InlineData("courier")]
    public async Task GeneratesPdfWithCyrillicInEveryFontStyle(string font)
    {
        var operations = JsonSerializer.Deserialize<JsonElement>($$$"""
            [
              {"insert":"Обычный\n","attributes":{"font":"{{{font}}}"}},
              {"insert":"Полужирный\n","attributes":{"font":"{{{font}}}","bold":true}},
              {"insert":"Курсив\n","attributes":{"font":"{{{font}}}","italic":true}},
              {"insert":"Полужирный курсив\n","attributes":{"font":"{{{font}}}","bold":true,"italic":true}}
            ]
            """);
        var renderer = new PaperReceiptPdf(Microsoft.Extensions.Logging.Abstractions.NullLogger<PaperReceiptPdf>.Instance);
        var bytes = await renderer.CreateAsync(operations, CancellationToken.None);
        using var stream = new MemoryStream(bytes);
        using var pdf = PdfSharp.Pdf.IO.PdfReader.Open(stream);
        Assert.Equal(1, pdf.PageCount);
    }

    [Fact]
    public async Task PaginatesLongParagraphAfterFieldSubstitution()
    {
        var template = PaperReceiptContent.ReadTemplate("""
            [{"insert":"Тема: "},{"insert":{"paperField":"title"}},{"insert":"\n"}]
            """);
        var operations = PaperReceiptContent.Render(template, new Dictionary<string, string>
        {
            ["title"] = string.Concat(Enumerable.Repeat("Продолжение подставленного текста. ", 250))
        });
        var renderer = new PaperReceiptPdf(Microsoft.Extensions.Logging.Abstractions.NullLogger<PaperReceiptPdf>.Instance);
        var bytes = await renderer.CreateAsync(operations, CancellationToken.None);
        using var stream = new MemoryStream(bytes);
        using var pdf = PdfSharp.Pdf.IO.PdfReader.Open(stream);
        Assert.True(pdf.PageCount > 1);
        for (var index = 0; index < pdf.PageCount; index++)
            Assert.True(pdf.Pages[index].Contents.Elements.Count > 0);
    }

    [Theory]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Png, "png")]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Jpeg, "jpeg")]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Gif, "gif")]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Webp, "webp")]
    public async Task RendersSupportedImageFormats(SkiaSharp.SKEncodedImageFormat format, string mimeType)
    {
        using var bitmap = new SkiaSharp.SKBitmap(2, 2);
        bitmap.Erase(SkiaSharp.SKColors.White);
        using var encoded = format == SkiaSharp.SKEncodedImageFormat.Gif ? null : bitmap.Encode(format, 90);
        var data = encoded is null ? "R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" :
            Convert.ToBase64String(encoded.ToArray());
        var operations = JsonSerializer.SerializeToElement(new[] { new { insert = new { image = $"data:image/{mimeType};base64,{data}" } } });
        var renderer = new PaperReceiptPdf(Microsoft.Extensions.Logging.Abstractions.NullLogger<PaperReceiptPdf>.Instance);
        var bytes = await renderer.CreateAsync(operations, CancellationToken.None);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.Contains("/Subtype/Image", System.Text.Encoding.Latin1.GetString(bytes).Replace(" ", ""));
    }

    [Fact]
    public async Task HonorsCancellationBeforeGeneration()
    {
        var renderer = new PaperReceiptPdf(Microsoft.Extensions.Logging.Abstractions.NullLogger<PaperReceiptPdf>.Instance);
        await Assert.ThrowsAsync<OperationCanceledException>(() => renderer.CreateAsync(default, new CancellationToken(true)));
    }

    [Fact]
    public void PreservesFormattingAndParagraphsInPdfTableCells()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"Кириллица","attributes":{"bold":true,"italic":true,"size":"18pt"}},
             {"insert":{"lineBreak":true},"attributes":{"paragraphAlign":"right","paragraphList":"ordered"}},
             {"insert":"Вторая строка"},{"insert":"\n","attributes":{"table":"row","cellList":"ordered"}}]
            """);
        var document = PaperReceiptPdf.CreateDocument(operations);
        var table = Assert.IsType<MigraDoc.DocumentObjectModel.Tables.Table>(document.Sections[0].Elements[0]);
        var cell = table.Rows[0].Cells[0];
        Assert.Equal(2, cell.Elements.Count);
        var first = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(cell.Elements[0]);
        Assert.Equal(MigraDoc.DocumentObjectModel.ParagraphAlignment.Right, first.Format.Alignment);
        Assert.Equal("1. ", Assert.IsType<MigraDoc.DocumentObjectModel.Text>(first.Elements[0]).Content);
        var formatted = first.Elements.OfType<MigraDoc.DocumentObjectModel.FormattedText>().Single();
        Assert.True(formatted.Font.Bold);
        Assert.True(formatted.Font.Italic);
        Assert.Equal(18, formatted.Font.Size.Point);
    }

    private sealed class CapturingPdfRenderer : IPaperReceiptPdf
    {
        internal static readonly byte[] Bytes = "%PDF-1.7\n"u8.ToArray();
        internal JsonElement? Operations { get; private set; }
        internal bool Fail { get; set; }
        internal PaperPdfLayout Layout { get; private set; }

        public Task<byte[]> CreateAsync(JsonElement operations, CancellationToken cancellationToken,
            PaperPdfLayout layout = PaperPdfLayout.Receipt)
        {
            if (Fail) throw new PaperReceiptPdfException(new InvalidOperationException());
            Operations = operations;
            Layout = layout;
            return Task.FromResult(Bytes);
        }
    }

    [Fact]
    public void PreservesExplicitListNumberInHtmlAndPdf()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"First"},{"insert":"\n","attributes":{"list":"ordered","listNumber":"7"}},
             {"insert":"Child"},{"insert":"\n","attributes":{"list":"ordered","listLevel":"2"}},
             {"insert":"Next child"},{"insert":"\n","attributes":{"list":"ordered","listLevel":"2"}},
             {"insert":"Second"},{"insert":"\n","attributes":{"list":"ordered"}},
             {"insert":"Other child"},{"insert":"\n","attributes":{"list":"ordered","listLevel":"2"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("<ol><li value=\"7\"", html);
        Assert.Contains("7.1. Child", html);
        Assert.Contains("7.2. Next child", html);
        Assert.Contains("8.1. Other child", html);

        var paragraphs = PaperReceiptPdf.CreateDocument(operations).Sections[0].Elements;
        Assert.Equal("7. ", NumberPrefix(paragraphs[0]));
        Assert.Equal("7.1. ", NumberPrefix(paragraphs[1]));
        Assert.Equal("7.2. ", NumberPrefix(paragraphs[2]));
        Assert.Equal("8. ", NumberPrefix(paragraphs[3]));
        Assert.Equal("8.1. ", NumberPrefix(paragraphs[4]));

        static string NumberPrefix(object element)
        {
            var paragraph = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(element);
            return Assert.IsType<MigraDoc.DocumentObjectModel.Text>(paragraph.Elements[0]).Content;
        }
    }

    [Fact]
    public void FormatsOrderedListMarkersIndependentlyInHtmlAndPdf()
    {
        var operations = JsonSerializer.Deserialize<JsonElement>("""
            [{"insert":"First"},{"insert":"\n","attributes":{"list":"ordered","listNumber":"7",
              "listMarkerBold":"1","listMarkerItalic":"1","listMarkerFont":"georgia","listMarkerSize":"24pt"}},
             {"insert":"Child"},{"insert":"\n","attributes":{"list":"ordered","listLevel":"2","listMarkerItalic":"1"}},
             {"insert":"Second"},{"insert":"\n","attributes":{"list":"ordered"}}]
            """);
        Assert.All(operations.EnumerateArray(), operation => Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));

        var html = Assert.IsType<TextPart>(PaperReceiptEmail.CreateBody(operations)).Text;
        Assert.Contains("value=\"7\" style=\"white-space:pre-wrap;list-style-type:none;\">", html);
        Assert.Contains("<span style=\"font-family:Georgia,serif;font-size:24pt;\"><em><strong>7.</strong></em></span> First", html);
        Assert.Contains("<em>7.1.</em> Child", html);
        Assert.Contains("<li style=\"white-space:pre-wrap;\">Second</li>", html);

        var paragraphs = PaperReceiptPdf.CreateDocument(operations).Sections[0].Elements;
        var first = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(paragraphs[0]);
        var marker = Assert.IsType<MigraDoc.DocumentObjectModel.FormattedText>(first.Elements[0]);
        Assert.True(marker.Font.Bold);
        Assert.True(marker.Font.Italic);
        Assert.Equal("Georgia", marker.Font.Name);
        Assert.Equal(24, marker.Font.Size.Point);
        var itemText = Assert.IsType<MigraDoc.DocumentObjectModel.FormattedText>(first.Elements[2]);
        Assert.False(itemText.Font.Bold);
        Assert.False(itemText.Font.Italic);
        var second = Assert.IsType<MigraDoc.DocumentObjectModel.Paragraph>(paragraphs[2]);
        Assert.Equal("8. ", Assert.IsType<MigraDoc.DocumentObjectModel.Text>(second.Elements[0]).Content);
    }

    [Theory]
    [InlineData("""{"insert":"text","attributes":{"list":"ordered","listMarkerBold":"1"}}""")]
    [InlineData("""{"insert":"\n","attributes":{"list":"bullet","listMarkerItalic":"1"}}""")]
    [InlineData("""{"insert":"\n","attributes":{"list":"ordered","listMarkerSize":"99pt"}}""")]
    [InlineData("""{"insert":"\n","attributes":{"list":"ordered","listMarkerFont":"unknown"}}""")]
    public void RejectsUnsupportedOrderedListMarkerAttributes(string json)
    {
        Assert.False(PaperReceiptContent.IsSupportedOperation(JsonSerializer.Deserialize<JsonElement>(json)));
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
