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
}
