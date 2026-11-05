using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

public static class PelicanDataDatabaseInitializer
{
    public static async Task ApplyMigrationsAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }
}