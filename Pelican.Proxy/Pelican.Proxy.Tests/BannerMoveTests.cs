using Pelican.Proxy.Common;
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
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreatingABannerPersistsItsInitialVisibility(bool isVisible)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProxyDbContext>().UseSqlite(connection).Options;
        await using var database = new ProxyDbContext(options);
        await database.Database.EnsureCreatedAsync();
        database.Add(new JosModule { Id = 74 });
        await database.SaveChangesAsync();

        using var logger = new LoggerConfiguration().CreateLogger();
        var banners = new BannersService(database, logger);
        var dto = new BannerCreateDto(74, "", "blue", "Конференция", "Название", new DateTime(2027, 5, 1), null);
        var created = await banners.CreateBannerAsync(isVisible ? dto : dto with { IsVisible = false });

        Assert.Equal(isVisible, created.IsVisible);
        database.ChangeTracker.Clear();
        var stored = Assert.Single(await banners.GetBannersAsync(74));
        Assert.Equal(created.Id, stored.Id);
        Assert.Equal(isVisible, stored.IsVisible);
        Assert.Equal(isVisible, database.JosModules.Find(74)!.Content.Contains("<table", StringComparison.Ordinal));
    }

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

        var schedule = new BannerScheduleDto(new DateOnly(2027, 4, 1), new DateOnly(2027, 6, 1));
        await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(IsVisible: false, Schedule: schedule));

        var left = await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(Side: 80));
        Assert.NotNull(left);
        Assert.Equal(original.Id, left.Id);
        Assert.Equal(80, left.Side);
        Assert.False(left.IsVisible);
        Assert.Equal(schedule, left.Schedule);
        Assert.DoesNotContain("<table", database.JosModules.Find(80)!.Content);
        Assert.Empty(await banners.GetBannersAsync(74));

        var right = await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(Side: 74));
        Assert.NotNull(right);
        Assert.Equal(original.Id, right.Id);
        Assert.Equal(74, right.Side);
        Assert.Empty(await banners.GetBannersAsync(80));
        var moved = Assert.Single(await banners.GetBannersAsync(74));
        Assert.Equal(original.Id, moved.Id);
        Assert.False(moved.IsVisible);
        Assert.Equal(schedule, moved.Schedule);

        var visible = await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(IsVisible: true));
        Assert.NotNull(visible);
        Assert.True(visible.IsVisible);
        Assert.Equal(schedule, visible.Schedule);
        Assert.Contains("<table", database.JosModules.Find(74)!.Content);

        await banners.UpdateBannerAsync(original.Id, new BannerUpdateDto(Schedule: new BannerScheduleDto(null, null)));
        Assert.Null((await banners.GetBannerByIdAsync(original.Id))!.Schedule);
    }

    [Theory]
    [InlineData(1, 2, false)]
    [InlineData(2, 1, true)]
    [InlineData(2, 2, false)]
    [InlineData(2, null, true)]
    [InlineData(null, 2, false)]
    public void DueActionsAreAppliedInDateOrderAndConsumed(int? showDay, int? hideDay, bool expectedVisibility)
    {
        var id = Guid.NewGuid();
        var html = BannerHtmlParser.GenerateBannerHtml(id, "", "blue", "Type", "Title", "01.05.2027");
        var banner = Assert.Single(BannerHtmlParser.ParseBanners(html));
        DateOnly? show = showDay is int s ? new DateOnly(2027, 5, s) : null;
        DateOnly? hide = hideDay is int h ? new DateOnly(2027, 5, h) : null;
        var scheduled = BannerHtmlParser.ChangePublication(banner, false, new BannerScheduleDto(show, hide));

        var today = new DateOnly(2027, 5, 3);
        var updated = BannerVisibilityWorker.ApplyDueActions(scheduled, today);
        var result = Assert.Single(BannerHtmlParser.ParseBanners(updated));
        Assert.Equal(id, result.Id);
        Assert.Equal(expectedVisibility, result.IsVisible);
        Assert.Equal("Title", result.Title);
        Assert.Null(result.Schedule);
        Assert.Equal(expectedVisibility, updated.Contains("<table", StringComparison.Ordinal));
        Assert.Equal(updated, BannerVisibilityWorker.ApplyDueActions(updated, today));
    }

    [Fact]
    public void FutureActionSurvivesEarlierAction()
    {
        var html = BannerHtmlParser.GenerateBannerHtml(Guid.NewGuid(), "", "blue", "Type", "Title", "01.05.2027");
        var banner = Assert.Single(BannerHtmlParser.ParseBanners(html));
        var today = new DateOnly(2027, 5, 1);
        var tomorrow = today.AddDays(1);
        var scheduled = BannerHtmlParser.ChangePublication(banner, false, new BannerScheduleDto(today, tomorrow));

        var updated = BannerVisibilityWorker.ApplyDueActions(scheduled, today);
        var result = Assert.Single(BannerHtmlParser.ParseBanners(updated));
        Assert.True(result.IsVisible);
        Assert.Equal(new BannerScheduleDto(null, tomorrow), result.Schedule);
        Assert.False(Assert.Single(BannerHtmlParser.ParseBanners(
            BannerVisibilityWorker.ApplyDueActions(updated, tomorrow))).IsVisible);
    }
}
