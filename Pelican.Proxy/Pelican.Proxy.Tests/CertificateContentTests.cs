using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class CertificateContentTests
{
    [Theory]
    [InlineData("female", true, "выступила")]
    [InlineData("male", false, "выступил")]
    [InlineData("", false, "Доклад принят")]
    public void RendersFieldsAndConditions(string gender, bool indexed, string expected)
    {
        var template = PaperReceiptContent.ReadTemplate("""
            [
              {"insert":{"paperField":"certificateNumber"}},
              {"insert":{"paperField":"certificateDate"}},
              {"insert":{"paperField":"certificateRelease"}},
              {"insert":{"certificateGender":{"male":"выступил","female":"выступила","neutral":"Доклад принят"}},"attributes":{"bold":true}},
              {"insert":"\n"},
              {"insert":{"certificateIndexed":"Индексация в РИНЦ"}},
              {"insert":"Следующий абзац\n"}
            ]
            """);
        var request = new CertificateRequest(gender, "A-25/2026", new DateOnly(2026, 11, 24), 12, 2026, indexed);
        Assert.True(CertificateContent.IsValid(request));
        Assert.DoesNotContain("certificateGender\"", template.GetRawText());
        Assert.DoesNotContain("certificateIndexed\"", template.GetRawText());
        Assert.All(template.EnumerateArray(), operation =>
            Assert.True(PaperReceiptContent.IsSupportedOperation(operation, certificate: true)));

        var result = CertificateContent.Render(template, new Dictionary<string, string>(), request);
        var inserts = result.EnumerateArray().Select(operation => operation.GetProperty("insert").GetString()).ToArray();
        Assert.Equal("A-25/2026", inserts[0]);
        Assert.Equal("24 ноября 2026 года", inserts[1]);
        Assert.Equal("декабрь 2026 года", inserts[2]);
        Assert.Equal(expected, inserts[3]);
        Assert.True(result[3].GetProperty("attributes").GetProperty("bold").GetBoolean());
        Assert.Equal(indexed, inserts.Contains("Индексация в РИНЦ"));
        Assert.Equal(indexed ? 8 : 6, inserts.Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefaultCertificateUsesVisibilityAndOmitsHiddenParagraph(bool indexed)
    {
        var template = DefaultCertificateTemplate.Operations;
        Assert.All(template.EnumerateArray(), operation =>
            Assert.True(PaperReceiptContent.IsSupportedOperation(operation, certificate: true)));
        var request = new CertificateRequest("", "A-25", new DateOnly(2026, 11, 24), 12, 2026, indexed);
        var result = CertificateContent.Render(template, new Dictionary<string, string>(), request);
        var text = string.Concat(result.EnumerateArray().Select(operation => operation.GetProperty("insert").GetString()));
        Assert.Equal(indexed, text.Contains("Материалы конференции внесены"));
        Assert.Contains(indexed ? "2014 года).\n\nВыход сборника" : "с ISBN.\n\nВыход сборника", text);
    }

    [Theory]
    [InlineData(" Исх-17/26 ", "Исх-17/26")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void RendersOptionalOutgoingNumber(string? outgoingNumber, string? expected)
    {
        var template = PaperReceiptContent.ReadTemplate("""
            [{"insert":{"paperField":"certificateOutgoingNumber"}}]
            """);
        Assert.Contains(CertificateContent.Fields, field =>
            field.Key == "certificateOutgoingNumber" && field.Label == "Исх. номер");
        Assert.True(PaperReceiptContent.IsSupportedOperation(template[0], certificate: true));
        Assert.False(PaperReceiptContent.IsSupportedOperation(template[0]));

        var request = new CertificateRequest("", "A-25", new DateOnly(2026, 11, 24), 12, 2026, false, outgoingNumber);
        Assert.True(CertificateContent.IsValid(request));
        var result = CertificateContent.Render(template, new Dictionary<string, string>(), request);
        if (expected is null)
            Assert.Empty(result.EnumerateArray());
        else
            Assert.Equal(expected, Assert.Single(result.EnumerateArray()).GetProperty("insert").GetString());
    }

    [Fact]
    public void CertificatePdfUsesRequestedMarginsAndFitsTableWithinThem()
    {
        var operations = PaperReceiptContent.ReadTemplate("""
            [{"insert":"СПРАВКА"},{"insert":"\n","attributes":{"table":"row-1"}}]
            """);
        var document = PaperReceiptPdf.CreateDocument(operations, layout: PaperPdfLayout.Certificate);
        var section = document.Sections[0];
        Assert.Equal(MigraDoc.DocumentObjectModel.PageFormat.A4, section.PageSetup.PageFormat);
        Assert.Equal(20, section.PageSetup.LeftMargin.Millimeter, 6);
        Assert.Equal(10, section.PageSetup.RightMargin.Millimeter, 6);
        Assert.Equal(10, section.PageSetup.TopMargin.Millimeter, 6);
        Assert.Equal(10, section.PageSetup.BottomMargin.Millimeter, 6);

        var table = Assert.IsType<MigraDoc.DocumentObjectModel.Tables.Table>(section.Elements[0]);
        Assert.Equal(0, table.Rows.LeftIndent.Millimeter, 6);
        Assert.Equal(180, table.Columns[0].Width.Millimeter, 6);

        var receipt = PaperReceiptPdf.CreateDocument(operations);
        Assert.Equal(16, receipt.Sections[0].PageSetup.LeftMargin.Millimeter, 6);
        Assert.Equal(16, receipt.Sections[0].PageSetup.RightMargin.Millimeter, 6);
    }
}
