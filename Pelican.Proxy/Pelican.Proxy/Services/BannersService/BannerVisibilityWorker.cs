using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Common;
using Pelican.Proxy.Data;
using Pelican.Proxy.DTOs;

namespace Pelican.Proxy.Services.BannersService;

internal sealed class BannerVisibilityWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<BannerVisibilityWorker> logger) : BackgroundService
{
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    private readonly TimeSpan _interval = TimeSpan.FromMinutes(
        Math.Clamp(configuration.GetValue("BannerVisibility:CheckIntervalMinutes", 60), 1, 1440));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;
            var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Moscow));
            var midnight = TimeZoneInfo.ConvertTimeToUtc(localDate.AddDays(1).ToDateTime(TimeOnly.MinValue), Moscow);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<ProxyDbContext>();
                var modules = await database.JosModules.Where(module => module.Id == 74 || module.Id == 80)
                    .ToListAsync(stoppingToken);
                foreach (var module in modules)
                    module.Content = ApplyDueActions(module.Content, localDate);

                await database.SaveChangesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Banner content changed during the visibility check; pending actions will be retried.");
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not apply scheduled banner visibility changes.");
            }

            var nextCheck = now + _interval;
            if (midnight < nextCheck)
                nextCheck = midnight;

            var delay = nextCheck - DateTime.UtcNow;
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, stoppingToken);
        }
    }

    internal static string ApplyDueActions(string content, DateOnly today)
    {
        foreach (var banner in BannerHtmlParser.ParseBanners(content))
        {
            if (banner.Schedule is not { } schedule)
                continue;

            var showDue = schedule.ShowOn <= today;
            var hideDue = schedule.HideOn <= today;
            if (!showDue && !hideDue)
                continue;

            var visible = showDue && (!hideDue || schedule.ShowOn > schedule.HideOn);
            var remaining = new BannerScheduleDto(showDue ? null : schedule.ShowOn, hideDue ? null : schedule.HideOn);
            content = content.Replace(banner.HtmlBlock, BannerHtmlParser.ChangePublication(banner, visible, remaining),
                StringComparison.Ordinal);
        }
        return content;
    }
}
