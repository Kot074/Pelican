using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pelican.Storage.Database;

namespace Pelican.Storage.Extensions
{
    public static class DatabaseExtensions
    {
        public static void AddDatabase(this IServiceCollection services, string connectionString)
        {
            services.AddDbContext<PelicanDb>(options =>
            {
                options.UseNpgsql(connectionString);
            });
        }
    }
}
