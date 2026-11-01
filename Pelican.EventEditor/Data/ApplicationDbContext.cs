using Microsoft.EntityFrameworkCore;
using Pelican.Events.Models;

namespace Pelican.Events.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<FileName> FileNames => Set<FileName>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<FileName>(entity =>
        {
            entity.ToTable("FileNames");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(255)
                .HasColumnType("character varying(255)");

            entity.HasIndex(e => e.Name)
                .IsUnique()
                .HasDatabaseName("IX_FileNames_Name");

            entity.Property(e => e.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.Property(e => e.UpdatedAt);
        });
    }
}
