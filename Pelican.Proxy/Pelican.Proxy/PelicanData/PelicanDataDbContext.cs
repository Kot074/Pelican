using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using MySql.EntityFrameworkCore.Extensions;
using Pelican.Proxy.Email;

namespace Pelican.Proxy.PelicanData;

public sealed class PelicanDataDbContext(DbContextOptions<PelicanDataDbContext> options) : DbContext(options)
{
    public DbSet<PelicanUserEntity> Users => Set<PelicanUserEntity>();
    public DbSet<PelicanRefreshTokenEntity> RefreshTokens => Set<PelicanRefreshTokenEntity>();
    public DbSet<PelicanFileNameEntity> FileNames => Set<PelicanFileNameEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EmailAttempt>(entity =>
        {
            entity.ToTable("pelican_email_attempts");
            entity.Property(item => item.Scope).HasMaxLength(64);
            entity.Property(item => item.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<PaymentNotification>(entity =>
        {
            entity.ToTable("pelican_payment_notifications");
            entity.Property(item => item.Recipient).HasMaxLength(254).ForMySQLHasCharset("utf8mb4");
            entity.Property(item => item.Operations).HasColumnType("longtext").ForMySQLHasCharset("utf8mb4");
            entity.HasIndex(item => item.AvailableAt);
            entity.Property(item => item.RefundId).HasDefaultValue(Guid.Empty);
            entity.HasIndex(item => new { item.PaperId, item.RefundId }).IsUnique();
            entity.HasOne<ConferencePaper>().WithMany().HasForeignKey(item => item.PaperId);
        });

        modelBuilder.Entity<SharedTemplateField>(entity =>
        {
            entity.ToTable("pelican_shared_template_fields");
            entity.Property(f => f.Key).HasMaxLength(4);
            entity.HasIndex(f => f.Key).IsUnique();
            entity.Property(f => f.Label).HasMaxLength(160).ForMySQLHasCharset("utf8mb4");
            entity.Property(f => f.Value).HasMaxLength(4096).ForMySQLHasCharset("utf8mb4");
        });

        modelBuilder.Entity<EmailSettings>(entity =>
        {
            entity.ToTable("pelican_email_settings");
            entity.Property(settings => settings.Id).ValueGeneratedNever();
            entity.Property(settings => settings.Host).HasMaxLength(253).IsConcurrencyToken();
            entity.Property(settings => settings.Port).IsConcurrencyToken();
            entity.Property(settings => settings.ImplicitTls).IsConcurrencyToken();
            entity.Property(settings => settings.Sender).HasMaxLength(254).ForMySQLHasCharset("utf8mb4");
            entity.Property(settings => settings.SenderDisplayName).HasMaxLength(254).ForMySQLHasCharset("utf8mb4");
            entity.Property(settings => settings.Username).HasMaxLength(254).ForMySQLHasCharset("utf8mb4").IsConcurrencyToken();
            entity.Property(settings => settings.EncryptedPassword).HasColumnType("text").IsConcurrencyToken();
            entity.HasData(new EmailSettings());
        });

        modelBuilder.Entity<PaperReceiptTemplate>(entity =>
        {
            entity.ToTable("pelican_paper_receipt_template");
            entity.Property(template => template.Id).ValueGeneratedNever();
            entity.Property(template => template.Operations).HasColumnType("longtext").ForMySQLHasCharset("utf8mb4");
            entity.Property(template => template.DocumentOperations).HasColumnType("longtext").ForMySQLHasCharset("utf8mb4");
            entity.HasData(new PaperReceiptTemplate { Id = PaperReceiptTemplate.SharedId });
        });

        modelBuilder.Entity<ConferenceEntity>(entity =>
        {
            entity.ToTable("pelican_conferences");
            entity.Property(item => item.Kind).HasMaxLength(32).HasDefaultValue(ConferenceKinds.Conference);
            entity.HasIndex(item => item.BannerId).IsUnique();
            entity.Property(item => item.EventDate)
                .HasConversion(new ValueConverter<DateOnly?, DateTime?>(
                    date => date.HasValue ? date.Value.ToDateTime(TimeOnly.MinValue) : null,
                    date => date.HasValue ? DateOnly.FromDateTime(date.Value) : null))
                .HasColumnType("date");
            entity.Property(item => item.Name).HasMaxLength(255);
        });
        modelBuilder.Entity<ConferencePaper>(entity =>
        {
            entity.ToTable("pelican_conference_papers");
            entity.Property(item => item.IncomingNumber).HasMaxLength(150);
            entity.Property(item => item.AuthorName).HasMaxLength(767);
            entity.Property(item => item.ProcessorName).HasMaxLength(255);
            entity.Property(item => item.Details).HasColumnType("longtext");
            entity.HasIndex(item => new { item.ConferenceId, item.IncomingNumber }).IsUnique();
            entity.HasOne<ConferenceEntity>().WithMany().HasForeignKey(item => item.ConferenceId);
        });

        modelBuilder.Entity<ConferenceRefund>(entity =>
        {
            entity.ToTable("pelican_conferences_refunds");
            foreach (var property in entity.Metadata.GetProperties().Where(property => property.ClrType == typeof(string)))
                entity.Property(property.Name).HasMaxLength(500).ForMySQLHasCharset("utf8mb4");
            entity.Property(item => item.RegistrationDate).HasColumnType("date");
            entity.Property(item => item.DispatchDate).HasColumnType("date");
            entity.Property(item => item.RefundDate).HasColumnType("date");
            entity.Property(item => item.DeliveryDate).HasColumnType("date");
            entity.Property(item => item.Status).HasMaxLength(50);
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.HasIndex(item => item.PaperId);
            entity.HasIndex(item => item.RegistrationDate);
            entity.HasIndex(item => item.RefundDate);
        });

        modelBuilder.Entity<ConsumerEntity>(entity =>
        {
            entity.ToTable("pelican_consumers_consumer");
            foreach (var property in entity.Metadata.GetProperties().Where(property => property.ClrType == typeof(string)))
            {
                entity.Property(property.Name).HasMaxLength(255).ForMySQLHasCharset("utf8mb4");
            }
        });
        modelBuilder.Entity<LegacyConsumerMapping>(entity =>
        {
            entity.ToTable("pelican_consumers_legacy_mapping");
            entity.HasKey(mapping => mapping.SourceId);
            entity.Property(mapping => mapping.SourceId).ValueGeneratedNever();
        });
        modelBuilder.Entity<ConsumerPhoneEntity>(entity =>
        {
            entity.ToTable("pelican_consumers_phone");
            entity.Property(phone => phone.Number).HasMaxLength(64).ForMySQLHasCharset("utf8mb4");
            entity.HasOne<ConsumerEntity>().WithMany(card => card.Phones)
                .HasForeignKey(phone => phone.ConsumerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PelicanUserEntity>(entity =>
        {
            entity.ToTable("pelican_users_users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Birthday)
                .HasConversion(new ValueConverter<DateOnly?, DateTime?>(
                    birthday => birthday.HasValue ? birthday.Value.ToDateTime(TimeOnly.MinValue) : null,
                    birthday => birthday.HasValue ? DateOnly.FromDateTime(birthday.Value) : null))
                .HasColumnType("date");
            entity.Property(user => user.Name).HasMaxLength(255).IsRequired().ForMySQLHasCharset("utf8mb4");
            entity.Property(user => user.LastName).HasMaxLength(255).IsRequired().ForMySQLHasCharset("utf8mb4");
            entity.Property(user => user.Patronymic).HasMaxLength(255).IsRequired().ForMySQLHasCharset("utf8mb4");
            entity.Property(user => user.Email).HasMaxLength(191).IsRequired();
            entity.Property(user => user.Phone).HasMaxLength(64).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(user => user.Role).HasMaxLength(64).IsRequired();
            entity.HasIndex(user => user.Phone).IsUnique();
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<PelicanRefreshTokenEntity>(entity =>
        {
            entity.ToTable("pelican_users_refresh_tokens");
            entity.HasKey(token => token.Id);
            entity.Property(token => token.Token).HasMaxLength(255).IsRequired();
            entity.Property(token => token.UserIdRef).HasMaxLength(36).IsRequired();
            entity.HasIndex(token => token.Token).IsUnique();
            entity.HasIndex(token => token.UserId);
            entity.HasOne(token => token.User).WithMany(user => user.RefreshTokens)
                .HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PelicanFileNameEntity>(entity =>
        {
            entity.ToTable("pelican_event_editor_file_names");
            entity.HasKey(fileName => fileName.Id);
            entity.Property(fileName => fileName.Id).ValueGeneratedOnAdd();
            entity.Property(fileName => fileName.Name).HasMaxLength(255).IsRequired();
            entity.HasIndex(fileName => fileName.Name).IsUnique();
        });

    }
}
