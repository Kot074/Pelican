using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.Models;

namespace Pelican.Users.Data;

public class DatabaseInitializer
{
    private readonly ApplicationDbContext _context;
    private readonly string _connectionString;

    public DatabaseInitializer(ApplicationDbContext context, IConfiguration configuration)
    {
        _context = context;
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public void Initialize()
    {
        var maxRetries = 5;
        var retryDelay = 3000;

        for (var i = 0; i < maxRetries; i++)
        {
            try
            {
                if (!DatabaseExists())
                {
                    CreateDatabase();
                }

                _context.Database.Migrate();
                SeedAdminUser();
                return;
            }
            catch (Exception ex) when (i < maxRetries - 1)
            {
                Thread.Sleep(retryDelay);
            }
        }
    }

    private bool DatabaseExists()
    {
        try
        {
            _context.Database.OpenConnection();
            var dbName = new Npgsql.NpgsqlConnectionStringBuilder(_connectionString).Database;
            var masterConnection = new Npgsql.NpgsqlConnection(
                new Npgsql.NpgsqlConnectionStringBuilder(_connectionString) { Database = "postgres" }.ConnectionString);
            masterConnection.Open();

            var command = masterConnection.CreateCommand();
            command.CommandText = $"SELECT 1 FROM pg_database WHERE datname = '{dbName}'";
            var result = command.ExecuteScalar();
            return result != null;
        }
        catch
        {
            return false;
        }
    }

    private void CreateDatabase()
    {
        var dbName = new Npgsql.NpgsqlConnectionStringBuilder(_connectionString).Database;
        var masterConnection = new Npgsql.NpgsqlConnection(
            new Npgsql.NpgsqlConnectionStringBuilder(_connectionString) { Database = "postgres" }.ConnectionString);

        masterConnection.Open();

        var command = masterConnection.CreateCommand();
        command.CommandText = $"CREATE DATABASE {dbName}";
        command.ExecuteNonQuery();
    }

    private void SeedAdminUser()
    {
        Console.WriteLine("[SEED] Checking if users exist...");
        if (_context.Users.Any())
        {
            Console.WriteLine("[SEED] Users already exist, skipping seed");
            return;
        }

        Console.WriteLine("[SEED] Creating admin user...");
        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            Phone = PhoneNormalizer.Normalize("1234567890"),
            Email = "admin@system.local",
            PasswordHash = PasswordHasher.Hash("123456"),
            Role = "Admin",
            Name = "System",
            LastName = "Admin",
            CreatedAt = DateTime.UtcNow
        };

        Console.WriteLine("[SEED] Creating test user...");
        var testUser = new User
        {
            Id = Guid.NewGuid(),
            Phone = PhoneNormalizer.Normalize("9054851658"),
            Email = "test@system.local",
            PasswordHash = PasswordHasher.Hash("Kot_2398"),
            Role = "User",
            Name = "Test",
            LastName = "User",
            CreatedAt = DateTime.UtcNow
        };

        _context.Users.Add(adminUser);
        _context.Users.Add(testUser);
        _context.SaveChanges();
        Console.WriteLine("[SEED] Seed completed successfully");
    }
}
