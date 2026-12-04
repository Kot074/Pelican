using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferenceRefundTests
{
    [Fact]
    public void FilterCombinesNameTermsAndInclusiveDateBounds()
    {
        var date = new DateOnly(2026, 12, 2);
        var filter = new ConferenceRefundFilter("Иванов Пеликан", date, date, date, date);
        var matching = new ConferenceRefund
        {
            LastName = "Иванов", Conference = "Пеликан", RegistrationDate = date.ToDateTime(TimeOnly.MinValue),
            RefundDate = date.ToDateTime(TimeOnly.MinValue)
        };
        var wrongConference = new ConferenceRefund
        {
            LastName = matching.LastName, Conference = "Другой", RegistrationDate = matching.RegistrationDate,
            RefundDate = matching.RefundDate
        };
        var missingDate = new ConferenceRefund
        {
            LastName = matching.LastName, Conference = matching.Conference, RegistrationDate = matching.RegistrationDate
        };

        Assert.True(filter.IsValid);
        Assert.Same(matching, Assert.Single(filter.Apply(new[] { matching, wrongConference, missingDate }.AsQueryable())));
        Assert.False((filter with { RegistrationFrom = date.AddDays(1) }).IsValid);
    }

    [Fact]
    public void FilterTranslatesToMySql()
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL("Server=localhost;Database=query_test;User=query_test;Password=unused").Options;
        using var database = new PelicanDataDbContext(options);
        var date = new DateOnly(2026, 12, 2);
        var sql = new ConferenceRefundFilter("Иванов", date, date, date, date)
            .Apply(database.Set<ConferenceRefund>()).ToQueryString();

        Assert.Contains("pelican_conferences_refunds", sql);
        Assert.Contains("RegistrationDate", sql);
        Assert.Contains("RefundDate", sql);
        Assert.Contains("LastName", sql);
    }

    [Fact]
    public async Task NonAdminCannotReadExportOrDeleteRegistryEntries()
    {
        using var database = new PelicanDataDbContext(new DbContextOptionsBuilder<PelicanDataDbContext>().Options);
        var controller = new ConferenceRefundController(database)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "User")], "test"))
                }
            }
        };
        var filter = new ConferenceRefundFilter(null, null, null, null, null);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.List(filter, default)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.Export(filter, default)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await controller.Delete(Guid.NewGuid(), default)).StatusCode);
    }

    [Fact]
    public async Task AdminDeletesOnlyTheRequestedRefundAndCanRetry()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var database = new PelicanDataDbContext(
            new DbContextOptionsBuilder<PelicanDataDbContext>().UseSqlite(connection).Options);
        await database.Database.EnsureCreatedAsync();
        var target = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = Guid.NewGuid() };
        var remaining = new ConferenceRefund { Id = Guid.NewGuid(), PaperId = target.PaperId };
        database.AddRange(target, remaining);
        await database.SaveChangesAsync();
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

        Assert.IsType<NoContentResult>(await controller.Delete(target.Id, default));
        Assert.IsType<NoContentResult>(await controller.Delete(target.Id, default));
        Assert.Equal(remaining.Id, await database.Set<ConferenceRefund>().Select(item => item.Id).SingleAsync());
    }
}
