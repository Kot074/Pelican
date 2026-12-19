using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Models;

namespace Pelican.Proxy.Data;

public class ProxyDbContext(DbContextOptions<ProxyDbContext> options) : DbContext(options)
{
    public DbSet<JosSection> JosSections => Set<JosSection>();
    public DbSet<JosCategory> JosCategories => Set<JosCategory>();
    public DbSet<JosContent> JosContents => Set<JosContent>();
    public DbSet<JosContentFrontpage> JosContentFrontpages => Set<JosContentFrontpage>();
    public DbSet<JosModule> JosModules => Set<JosModule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<JosSection>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("jos_sections");
        });

        modelBuilder.Entity<JosCategory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("jos_categories");
            entity.HasIndex(e => e.Section, "idx_section");
        });

        modelBuilder.Entity<JosContent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("jos_content");
            entity.HasIndex(e => e.SectionId, "idx_sectionid");
            entity.HasIndex(e => e.CatId, "idx_catid");

            // Database default для PublishDown и PublishUp — MySQL zero datetime
            entity.Property(e => e.PublishDown)
                .HasDefaultValueSql("'0000-00-00 00:00:00'");
            entity.Property(e => e.PublishUp)
                .HasDefaultValueSql("'0000-00-00 00:00:00'");
        });

        modelBuilder.Entity<JosModule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("jos_modules");
            entity.Property(module => module.Content).IsConcurrencyToken();
        });

        modelBuilder.Entity<JosContentFrontpage>(entity =>
        {
            entity.HasKey(e => e.ContentId).HasName("PRIMARY");
            entity.ToTable("jos_content_frontpage");
        });

    }
}
