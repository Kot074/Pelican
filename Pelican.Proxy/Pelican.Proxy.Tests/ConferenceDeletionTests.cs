using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferenceDeletionTests
{
    [Fact]
    public async Task MySqlDeleteUsesParametersAndNoTableAlias()
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused")
            .AddInterceptors(new StopConnection(), new CaptureCommand()).Options;
        await using var database = new PelicanDataDbContext(options);
        var conferenceId = Guid.NewGuid();
        var paperId = Guid.NewGuid();
        var error = await Assert.ThrowsAsync<ConnectionReachedException>(() =>
            ConferencePaperStorage.DeleteAsync(database, conferenceId, paperId, CancellationToken.None));
        Assert.DoesNotContain(" AS ", error.Message);
        Assert.Contains("WHERE Id = @p0 AND ConferenceId = @p1", error.Message);
        Assert.Equal(new object[] { paperId, conferenceId }, error.Values);
        Assert.DoesNotContain(paperId.ToString(), error.Message);
    }

    [Fact]
    public async Task DeleteRemovesOnlyPaperInSpecifiedConference()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var conference = ConferenceRules.Create("First");
        var otherConference = ConferenceRules.Create("Second");
        var paper = new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "1" };
        var otherPaper = new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "2" };
        var outsidePaper = new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = otherConference.Id, IncomingNumber = "1" };
        database.AddRange(conference, otherConference, paper, otherPaper, outsidePaper);
        await database.SaveChangesAsync();

        Assert.Equal(0, await ConferencePaperStorage.DeleteAsync(database, otherConference.Id, paper.Id, CancellationToken.None));
        Assert.Equal(1, await ConferencePaperStorage.DeleteAsync(database, conference.Id, paper.Id, CancellationToken.None));
        Assert.Equal(0, await ConferencePaperStorage.DeleteAsync(database, conference.Id, paper.Id, CancellationToken.None));
        var remaining = await database.Set<ConferencePaper>().AsNoTracking().Select(item => item.Id).ToListAsync();
        Assert.Equal(2, remaining.Count);
        Assert.Contains(otherPaper.Id, remaining);
        Assert.Contains(outsidePaper.Id, remaining);
    }

    private sealed class ConnectionReachedException(DbCommand command) : Exception(command.CommandText)
    {
        public object[] Values { get; } = command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value!).ToArray();
    }
    private sealed class CaptureCommand : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new ConnectionReachedException(command);
    }
    private sealed class StopConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }
}
