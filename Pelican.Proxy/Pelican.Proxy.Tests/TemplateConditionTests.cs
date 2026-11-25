using System.Text.Json;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class TemplateConditionTests
{
    [Theory]
    [InlineData(" Alpha  ", "первый")]
    [InlineData("Beta", "второй")]
    [InlineData("", "по умолчанию")]
    public void RendersFirstMatchingBranch(string title, string expected)
    {
        var template = PaperReceiptContent.ReadTemplate("""
            [
              {"insert":{"templateConditionalText":{"branches":[
                {"field":"title","operator":"equals","value":"alpha","text":"первый"},
                {"field":"title","operator":"filled","value":"","text":"второй"}
              ],"otherwise":"по умолчанию"}},"attributes":{"bold":true}},
              {"insert":"\n"},
              {"insert":{"templateConditionalParagraph":{"branches":[
                {"field":"title","operator":"notEquals","value":"beta","text":""},
                {"field":"title","operator":"empty","value":"","text":"пропущено из-за первой ветви"}
              ],"otherwise":"отдельный абзац"}}}
            ]
            """);

        Assert.All(template.EnumerateArray(), operation =>
            Assert.True(PaperReceiptContent.IsSupportedOperation(operation)));
        Assert.DoesNotContain("templateConditional", template.GetRawText());
        Assert.True(PaperReceiptContent.UsesField(template, "title"));
        Assert.False(PaperReceiptContent.UsesField(template, "coauthors"));

        var result = PaperReceiptContent.Render(template, new Dictionary<string, string> { ["title"] = title });
        Assert.Equal(expected, result[0].GetProperty("insert").GetString());
        Assert.True(result[0].GetProperty("attributes").GetProperty("bold").GetBoolean());
        Assert.Equal(title == "Beta" ? 4 : 2, result.GetArrayLength());
        if (title == "Beta")
        {
            Assert.Equal("отдельный абзац", result[2].GetProperty("insert").GetString());
            Assert.Equal("\n", result[3].GetProperty("insert").GetString());
        }
    }

    [Fact]
    public void ValidatesFieldAgainstTemplateCatalog()
    {
        var operation = JsonSerializer.Deserialize<JsonElement>("""
            {"insert":"Текст","attributes":{"templateVisibility":"{\"field\":\"certificateIndexedValue\",\"operator\":\"empty\",\"value\":\"\"}"}}
            """);

        Assert.False(PaperReceiptContent.IsSupportedOperation(operation));
        Assert.True(PaperReceiptContent.IsSupportedOperation(operation, certificate: true));
    }

    [Theory]
    [InlineData("Да", "filled", "", true)]
    [InlineData("Нет", "filled", "", false)]
    [InlineData("Да", "empty", "", false)]
    [InlineData("Нет", "empty", "", true)]
    [InlineData("Нет", "equals", "Нет", true)]
    [InlineData("Да", "notEquals", "Да", false)]
    public void AppliesVisibilityWithoutChangingInlineFormatting(string value, string operation, string expected,
        bool visible)
    {
        var attribute = JsonSerializer.Serialize(new { field = "noPrintedCopy", @operator = operation, value = expected });
        var template = JsonSerializer.SerializeToElement(new[]
        {
            new { insert = "Справка", attributes = new { bold = true, templateVisibility = (string?)attribute } },
            new { insert = "Общий текст", attributes = new { bold = true, templateVisibility = (string?)null } }
        });
        Assert.True(PaperReceiptContent.IsSupportedOperation(template[0]));
        Assert.True(PaperReceiptContent.UsesField(template, "noPrintedCopy"));

        var result = PaperReceiptContent.Render(template, new Dictionary<string, string> { ["noPrintedCopy"] = value });
        Assert.Equal(visible ? 2 : 1, result.GetArrayLength());
        Assert.Equal(visible ? "Справка" : "Общий текст", result[0].GetProperty("insert").GetString());
        Assert.True(result[0].GetProperty("attributes").GetProperty("bold").GetBoolean());
        Assert.False(result[0].GetProperty("attributes").TryGetProperty("templateVisibility", out _));
    }

    [Theory]
    [InlineData("receivedAt", "24.11.2026", "2026-11-24")]
    [InlineData("certificateDate", "24 ноября 2026 года", "2026-11-24")]
    [InlineData("certificateRelease", "декабрь 2026 года", "2026-12")]
    [InlineData("registrationTime", "09:10:00", "09:10")]
    [InlineData("total", "15,50", "15.5")]
    public void ComparesTypedValuesIndependentlyOfDisplay(string field, string displayed, string expected)
    {
        var fields = new Dictionary<string, string> { [field] = displayed };
        Assert.True(new TemplateCheck(field, "equals", expected).Matches(fields));
        Assert.False(new TemplateCheck(field, "notEquals", expected).Matches(fields));
        Assert.False(new TemplateCheck(field, "equals", "n/a").Matches(fields));
    }

    [Theory]
    [InlineData("total", "10,25", "2.5", "greater", true)]
    [InlineData("total", "-2,5", "2", "less", true)]
    [InlineData("total", "10,00", "1e1", "greater", false)]
    [InlineData("total", "10,00", "10", "less", false)]
    [InlineData("total", "", "10", "less", false)]
    [InlineData("certificateDate", "25 ноября 2026 года", "2026-11-24", "greater", true)]
    [InlineData("receivedAt", "01.02.2026", "2026-11-24", "less", true)]
    [InlineData("receivedAt", "24.11.2026", "2026-11-24", "less", false)]
    [InlineData("receivedAt", "", "2026-11-24", "greater", false)]
    public void OrdersNumbersAndDatesStrictly(string field, string current, string expected, string operation, bool matches)
    {
        var check = new TemplateCheck(field, operation, expected);
        Assert.True(check.IsValid(_ => true));
        Assert.Equal(matches, check.Matches(new Dictionary<string, string> { [field] = current }));
    }

    [Theory]
    [InlineData("title", "10")]
    [InlineData("noPrintedCopy", "1")]
    [InlineData("paidAt", "2026-02-31")]
    [InlineData("total", "")]
    public void RejectsUnsupportedOrdering(string field, string expected)
    {
        Assert.False(new TemplateCheck(field, "greater", expected).IsValid(_ => true));
        Assert.False(new TemplateCheck(field, "less", expected).IsValid(_ => true));
    }

    [Theory]
    [InlineData("title", "Научная конференция", "КОНФЕРЕНЦ", true, true)]
    [InlineData("title", "Научная конференция", "форум", true, false)]
    [InlineData("title", "", "а", true, false)]
    [InlineData("title", "Название", "   ", false, false)]
    [InlineData("total", "10", "1", false, false)]
    [InlineData("noPrintedCopy", "Да", "д", false, false)]
    public void SearchesForSubstringOnlyInTextFields(string field, string current, string expected, bool valid, bool matches)
    {
        var check = new TemplateCheck(field, "contains", expected);
        Assert.Equal(valid, check.IsValid(_ => true));
        Assert.Equal(matches, check.Matches(new Dictionary<string, string> { [field] = current }));
    }
}
