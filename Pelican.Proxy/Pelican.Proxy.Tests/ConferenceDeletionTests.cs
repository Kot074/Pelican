using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferenceDeletionTests
{
    [Fact]
    public async Task RenameAndDeleteRequireAdminAndAnActiveConference()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options;
        await using var database = new PelicanDataDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var eventDate = new DateOnly(2027, 5, 1);
        var conference = ConferenceRules.Create("First", eventDate);
        conference.Archived = true;
        var otherConference = ConferenceRules.Create("Second");
        database.AddRange(conference, otherConference,
            new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "1" },
            new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = conference.Id, IncomingNumber = "2" },
            new ConferencePaper { Id = Guid.NewGuid(), ConferenceId = otherConference.Id, IncomingNumber = "1" });
        await database.SaveChangesAsync();

        var controller = new ConferenceDataController(database)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var ct = CancellationToken.None;
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(
            await controller.Update(conference.Id, new ConferenceEdit("Changed"), ct)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.Delete(conference.Id, ct)).StatusCode);

        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, "Admin")], "Test"));
        Assert.IsType<ConflictObjectResult>(await controller.Update(conference.Id, new ConferenceEdit("Changed"), ct));
        Assert.IsType<ConflictObjectResult>(await controller.Delete(conference.Id, ct));
        var archived = await database.Set<ConferenceEntity>().AsNoTracking().SingleAsync(item => item.Id == conference.Id);
        Assert.Equal("First", archived.Name);
        Assert.True(archived.Archived);
        Assert.Equal(2, await database.Set<ConferencePaper>().CountAsync(paper => paper.ConferenceId == conference.Id));

        Assert.IsType<NoContentResult>(await controller.SetStatus(conference.Id, new ConferenceStatus(false), ct));
        Assert.IsType<BadRequestResult>(await controller.Update(conference.Id, new ConferenceEdit(" "), ct));
        Assert.IsType<NoContentResult>(await controller.Update(conference.Id, new ConferenceEdit("  Renamed  "), ct));
        var renamed = await database.Set<ConferenceEntity>().AsNoTracking().SingleAsync(item => item.Id == conference.Id);
        Assert.Equal("Renamed", renamed.Name);
        Assert.Equal(eventDate, renamed.EventDate);
        Assert.False(renamed.Archived);
        Assert.Equal(2, await database.Set<ConferencePaper>().CountAsync(paper => paper.ConferenceId == conference.Id));

        Assert.IsType<NoContentResult>(await controller.Delete(conference.Id, ct));
        Assert.IsType<NotFoundResult>(await controller.Delete(conference.Id, ct));
        Assert.IsType<NotFoundResult>(await controller.Update(conference.Id, new ConferenceEdit("Missing"), ct));
        Assert.Equal(otherConference.Id, (await database.Set<ConferenceEntity>().AsNoTracking().SingleAsync()).Id);
        Assert.Equal(otherConference.Id, (await database.Set<ConferencePaper>().AsNoTracking().SingleAsync()).ConferenceId);
    }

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
    public async Task MySqlRefundDeleteUsesAParameterAndNoTableAlias()
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused")
            .AddInterceptors(new StopConnection(), new CaptureCommand()).Options;
        await using var database = new PelicanDataDbContext(options);
        var controller = new ConferenceRefundController(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "test"))
                }
            }
        };
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<ConnectionReachedException>(() => controller.Delete(id, default));
        Assert.Equal("DELETE FROM pelican_conferences_refunds WHERE Id = @p0", error.Message);
        Assert.Equal(id, Assert.Single(error.Values));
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
