using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Common;

namespace Pelican.Proxy.PelicanData;

internal static class ConferenceBannerDates
{
    internal sealed record Banner(int ModuleId, string Content, BannerHtmlParser.BannerItem Item)
    {
        public DateOnly? Start => DateParser.Parse(Item.DateText).Start is { } date
            ? DateOnly.FromDateTime(date)
            : null;
    }

    public static async Task ResolveAsync(PelicanDataDbContext database, IReadOnlyCollection<ConferenceEntity> conferences,
        CancellationToken ct)
    {
        var linked = conferences.Where(item => item.BannerId.HasValue).ToArray();
        if (linked.Length == 0) return;

        var banners = await ReadAsync(database, ct);
        foreach (var item in linked)
        {
            if (banners.TryGetValue(item.BannerId!.Value, out var banner))
                item.EventDate = banner.Start;
        }
    }

    public static async Task<Banner?> FindAsync(PelicanDataDbContext database, Guid id, CancellationToken ct) =>
        (await ReadAsync(database, ct)).GetValueOrDefault(id);

    public static async Task<bool> MoveAsync(PelicanDataDbContext database, Banner banner, DateOnly start, CancellationToken ct)
    {
        var (oldStart, oldEnd) = DateParser.Parse(banner.Item.DateText);
        var duration = oldStart.HasValue && oldEnd.HasValue
            ? Math.Max(0, (oldEnd.Value - oldStart.Value).Days)
            : 0;
        var end = DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, start.DayNumber + duration));
        var dateText = DateParser.Format(start.ToDateTime(TimeOnly.MinValue), end.ToDateTime(TimeOnly.MinValue));
        var content = BannerHtmlParser.ReplaceDateInHtml(banner.Content, banner.Item, dateText);
        if (content is null) return false;

        // A module contains multiple banners. Match the exact HTML read before updating it.
        var count = database.Database.ProviderName == "MySql.EntityFrameworkCore"
            ? await database.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE jos_modules SET content = {content} WHERE id = {banner.ModuleId} AND BINARY content = BINARY {banner.Content}", ct)
            : await database.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE jos_modules SET content = {content} WHERE id = {banner.ModuleId} AND content = {banner.Content}", ct);
        return count == 1;
    }

    private static async Task<Dictionary<Guid, Banner>> ReadAsync(PelicanDataDbContext database, CancellationToken ct)
    {
        var modules = await database.Database.SqlQueryRaw<Module>(
            "SELECT id AS Id, content AS Content FROM jos_modules WHERE id IN (74, 80) ORDER BY id DESC").ToListAsync(ct);
        var banners = new Dictionary<Guid, Banner>();
        foreach (var module in modules)
        {
            foreach (var item in BannerHtmlParser.ParseBanners(module.Content))
                banners.TryAdd(item.Id, new Banner(module.Id, module.Content, item));
        }
        return banners;
    }

    private sealed class Module
    {
        public int Id { get; set; }
        public string Content { get; set; } = "";
    }
}
