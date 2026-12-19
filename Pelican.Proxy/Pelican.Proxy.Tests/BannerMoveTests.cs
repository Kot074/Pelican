using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Data;
using Pelican.Proxy.DTOs;
using Pelican.Proxy.Models;
using Pelican.Proxy.Services.BannersService;
using Serilog;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class BannerMoveTests
{
    [Fact]
    public async Task MovingABannerPreservesItsId()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProxyDbContext>().UseSqlite(connection).Options;
        await using var database = new ProxyDbContext(options);
        await database.Database.EnsureCreatedAsync();
        database.AddRange(new JosModule { Id = 74 }, new JosModule { Id = 80 });
        await database.SaveChangesAsync();

        using var logger = new LoggerConfiguration().CreateLogger();
        var banners = new BannersService(database, logger);
        var original = await banners.CreateBannerAsync(
            new BannerCreateDto(74, "", "blue", "Конференция", "Название", new DateTime(2027, 5, 1), null));

        var left = await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(Side: 80));
        Assert.NotNull(left);
        Assert.Equal(original.Id, left.Id);
        Assert.Equal(80, left.Side);
        Assert.Empty(await banners.GetBannersAsync(74));

        var right = await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(Side: 74));
        Assert.NotNull(right);
        Assert.Equal(original.Id, right.Id);
        Assert.Equal(74, right.Side);
        Assert.Empty(await banners.GetBannersAsync(80));
        Assert.Equal(original.Id, Assert.Single(await banners.GetBannersAsync(74)).Id);
    }
}
