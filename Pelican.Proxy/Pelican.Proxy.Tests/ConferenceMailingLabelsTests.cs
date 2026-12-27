using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferenceMailingLabelsTests
{
    private static readonly XNamespace Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Vml = "urn:schemas-microsoft-com:vml";

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(17, 3)]
    public void FillsEightTemplatePositionsPerPage(int count, int pages)
    {
        var labels = Enumerable.Range(1, count)
            .Select(i => new ConferenceMailingLabel($"Получатель {i} & семья", $"Адрес {i}", $"1000{i:00}"))
            .ToArray();

        var body = ReadBody(ConferenceMailingLabels.Create(labels, CancellationToken.None));
        var sheets = body.Elements(Word + "tbl").ToArray();
        Assert.Equal(pages, sheets.Length);
        Assert.Equal(pages - 1, body.Elements(Word + "p").Descendants(Word + "sectPr").Count());
        Assert.All(body.Descendants(Word + "sectPr"), section =>
        {
            Assert.Equal("11906", (string?)section.Element(Word + "pgSz")?.Attribute(Word + "w"));
            Assert.Equal("16838", (string?)section.Element(Word + "pgSz")?.Attribute(Word + "h"));
            Assert.Equal("400", (string?)section.Element(Word + "pgMar")?.Attribute(Word + "left"));
            Assert.Equal("400", (string?)section.Element(Word + "pgMar")?.Attribute(Word + "top"));
        });
        Assert.All(sheets, sheet =>
        {
            Assert.Equal(4, sheet.Elements(Word + "tr").Count());
            Assert.Equal(8, sheet.Descendants(Word + "tc").Count());
            Assert.All(sheet.Descendants(Word + "trHeight"), height =>
                Assert.Equal("4080", (string?)height.Attribute(Word + "val")));
        });
        var positions = sheets.SelectMany(sheet => sheet.Descendants(Word + "tc")).ToArray();
        for (var index = 0; index < count; index++)
        {
            var label = labels[index];
            var texts = positions[index].Descendants(Word + "t").Select(text => text.Value).ToArray();
            Assert.Contains(label.Recipient, texts);
            Assert.Contains(label.Address, texts);
            Assert.Equal(label.PostalCode, positions[index].Descendants(Vml + "shape").Single()
                .Descendants(Word + "t").Single().Value);
        }

        Assert.All(positions.Skip(count), cell => Assert.Empty(cell.Descendants(Word + "r")));
    }

    [Fact]
    public async Task ExportsAuthorsAndCoauthorsWithAddressesOnceForThisConference()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();

        var conference = ConferenceRules.Create("Конференция");
        var other = ConferenceRules.Create("Другая конференция");
        var empty = ConferenceRules.Create("Без адресов");
        var author = new ConsumerEntity
        {
            Id = Guid.NewGuid(), LastName = "Иванов", FirstName = "Иван", City = "Самара",
            Street = "ул. Полевая", HouseNumber = "12", ApartmentNumber = "3", PostalCode = "443100"
        };
        var coauthor = new ConsumerEntity
        {
            Id = Guid.NewGuid(), LastName = "Петров", FirstName = "Пётр", Recipient = "Редакция", City = "Казань"
        };
        var noAddress = new ConsumerEntity { Id = Guid.NewGuid(), LastName = "Сидоров", Country = "Россия" };
        var otherAuthor = new ConsumerEntity { Id = Guid.NewGuid(), LastName = "Кузнецов", City = "Омск" };
        database.AddRange(conference, other, empty, author, coauthor, noAddress, otherAuthor,
            Paper(conference, "1", author, coauthor, noAddress),
            Paper(conference, "2", coauthor, author),
            Paper(other, "1", otherAuthor),
            Paper(empty, "1", noAddress));
        await database.SaveChangesAsync();

        var controller = new ConferenceDataController(database);
        var file = Assert.IsType<FileContentResult>(await controller.MailingLabels(conference.Id, CancellationToken.None));
        var text = ReadBody(file.FileContents).Descendants(Word + "t").Select(node => node.Value).ToArray();
        Assert.Single(text, item => item == "Иванов Иван");
        Assert.Single(text, item => item == "Редакция");
        Assert.Contains("ул. Полевая, д. 12, кв. 3, Самара", text);
        Assert.Contains("443100", text);
        Assert.DoesNotContain("Сидоров", text);
        Assert.DoesNotContain("Кузнецов", text);
        Assert.IsType<NoContentResult>(await controller.MailingLabels(empty.Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await controller.MailingLabels(Guid.NewGuid(), CancellationToken.None));
    }

    private static ConferencePaper Paper(ConferenceEntity conference, string number, ConsumerEntity author,
        params ConsumerEntity[] coauthors) => new()
    {
        Id = Guid.NewGuid(),
        ConferenceId = conference.Id,
        AuthorId = author.Id,
        IncomingNumber = number,
        Details = JsonSerializer.Serialize(new { coauthors = coauthors.Select(client => client.Id) })
    };

    private static XElement ReadBody(byte[] content)
    {
        using var package = new ZipArchive(new MemoryStream(content));
        using var entry = package.GetEntry("word/document.xml")!.Open();
        return XDocument.Load(entry).Root!.Element(Word + "body")!;
    }
}
