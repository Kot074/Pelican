using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferenceParticipantQueryTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(500)]
    public void ParticipantQuerySupportsMySqlWithoutJsonTable(int participantCount)
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused")
            .Options;
        using var database = new PelicanDataDbContext(options);
        var participants = Enumerable.Range(0, participantCount).Select(_ => Guid.NewGuid()).ToArray();

        var sql = ConferenceRules.SelectParticipants(database.Set<ConsumerEntity>(), participants)
            .AsNoTracking().Include(card => card.Phones).ToQueryString();

        Assert.DoesNotContain("JSON_TABLE", sql, StringComparison.OrdinalIgnoreCase);
        foreach (var participant in participants)
            Assert.Contains(participant.ToString(), sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParticipantEmailQuerySupportsMySqlWithoutJsonTable()
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused")
            .Options;
        using var database = new PelicanDataDbContext(options);
        var participants = new[] { Guid.NewGuid(), Guid.NewGuid() };

        var sql = ConferenceRules.SelectParticipants(database.Set<ConsumerEntity>(), participants)
            .AsNoTracking().Select(card => card.Email).ToQueryString();

        Assert.DoesNotContain("JSON_TABLE", sql, StringComparison.OrdinalIgnoreCase);
        foreach (var participant in participants)
            Assert.Contains(participant.ToString(), sql, StringComparison.OrdinalIgnoreCase);
    }

}
