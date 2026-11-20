using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class PaperReceiptTemplateTests
{
    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR5sAAAAASUVORK5CYII=";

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
    [InlineData("""[{"delete":1}]""")]
    [InlineData("""[{"insert":"Текст","attributes":true}]""")]
    public async Task SaveRejectsUnsupportedOperations(string json)
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite("Data Source=:memory:").Options;
        await using var database = new PelicanDataDbContext(options);
        var controller = Controller(database, "Admin");
        var document = new PaperReceiptTemplateDocument(JsonSerializer.Deserialize<JsonElement>(json));

        Assert.IsType<BadRequestObjectResult>(await controller.Save(document, CancellationToken.None));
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
        var coauthor = new ConsumerEntity { Id = Guid.NewGuid(), LastName = "Иванова", FirstName = "Анна" };
        var paper = new ConferencePaper
        {
            Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "42", AuthorName = "  Иванов  Иван Иванович ",
            Details = JsonSerializer.Serialize(new PaperDetails("Исследование <A>", null, 2, "", [coauthor.Id],
                new() { ["payment2"] = 15.5m, ["certificate"] = 20m }, false), JsonSerializerOptions.Web)
        };
        database.AddRange(conference, coauthor, paper);
        await database.SaveChangesAsync();
        var operations = JsonSerializer.Deserialize<JsonElement>($$$"""
            [ {"insert":{"paperField":"title"},"attributes":{"bold":true,"font":"times","size":"18pt","color":"#1234ab"}},
              {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent"}},
              {"insert":{"paperField":"coauthors"}}, {"insert":{"paperField":"section"}},
              {"insert":{"paperField":"total"}}, {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent"}},
              {"insert":{"paperField":"authorShort"}}, {"insert":"\n"},
              {"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"240","height":"90"}}, {"insert":"\n","attributes":{"header":2}} ]
            """);
        var ct = CancellationToken.None;
        var editor = Controller(database, "Admin");
        Assert.IsType<NoContentResult>(await editor.Save(new(operations), ct));
        var viewer = Controller(database, "User");
        Assert.IsType<NotFoundResult>(await viewer.Generate(Guid.NewGuid(), paper.Id, ct));

        var result = Assert.IsType<OkObjectResult>(await viewer.Generate(conference.Id, paper.Id, ct));
        var document = Assert.IsType<PaperReceiptTemplateDocument>(result.Value);
        Assert.Null(document.Fields);
        var expected = JsonSerializer.Deserialize<JsonElement>($$$"""
            [ {"insert":"Исследование <A>","attributes":{"bold":true,"font":"times","size":"18pt","color":"#1234ab"}},
              {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent"}}, {"insert":"Иванова Анна"},
              {"insert":"51,00"}, {"insert":"\n","attributes":{"table":"row-001","tableBorder":"transparent"}},
              {"insert":"Иванов И.И."}, {"insert":"\n"},
              {"insert":{"image":"{{{Pixel}}}"},"attributes":{"width":"240","height":"90"}}, {"insert":"\n"} ]
            """);
        Assert.True(JsonElement.DeepEquals(expected, document.Operations));
        var reloaded = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await editor.Get(ct)).Value);
        Assert.Contains(reloaded.Fields!, field => field.Key == "authorShort" && field.Label == "Автор (инициалы)");
        Assert.True(JsonElement.DeepEquals(operations, reloaded.Operations));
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
