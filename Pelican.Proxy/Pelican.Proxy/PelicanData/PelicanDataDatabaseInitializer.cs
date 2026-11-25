using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace Pelican.Proxy.PelicanData;

public static class PelicanDataDatabaseInitializer
{
    public static async Task ApplyMigrationsAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PelicanDataDbContext>();
        if (context.Database.GetDbConnection() is MySqlConnection connection)
        {
            // Resumable MySQL DDL uses a session variable for prepared statements.
            var settings = new MySqlConnectionStringBuilder(connection.ConnectionString) { AllowUserVariables = true };
            context.Database.SetConnectionString(settings.ConnectionString);
        }
        await context.Database.MigrateAsync(cancellationToken);
    }
}