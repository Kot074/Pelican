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
        var template = JsonSerializer.Deserialize<JsonElement>("""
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
            {"insert":{"templateConditionalText":{"branches":[
              {"field":"certificateIndexedValue","operator":"empty","value":"","text":"Текст"}
            ],"otherwise":""}}}
            """);

        Assert.False(PaperReceiptContent.IsSupportedOperation(operation));
        Assert.True(PaperReceiptContent.IsSupportedOperation(operation, certificate: true));
    }
}
