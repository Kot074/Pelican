using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Pelican.Proxy.PelicanData;

namespace Pelican.Proxy.Data;

public sealed class PelicanDataDbContextFactory : IDesignTimeDbContextFactory<PelicanDataDbContext>
{
    public PelicanDataDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PelicanDataDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("ConnectionStrings__MySQL")
                ?? "Server=localhost;Database=pelican_design_time;User=root;Password=design-time-only")
            .Options;
        return new PelicanDataDbContext(options);
    }
}