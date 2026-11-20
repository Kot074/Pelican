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
        Assert.IsType<NoContentResult>(await editor.Save(document, ct));

        await using var otherSession = new PelicanDataDbContext(options);
        var reader = Controller(otherSession, "Admin");
        var loaded = Assert.IsType<PaperReceiptTemplateDocument>(Assert.IsType<OkObjectResult>(await reader.Get(ct)).Value);
        Assert.True(JsonElement.DeepEquals(operations, loaded.Operations));
    }

    [Theory]
    [InlineData("""[{"insert":{"image":"https://example.com/image.png"}}]""")]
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
