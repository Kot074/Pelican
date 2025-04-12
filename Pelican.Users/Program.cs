using System.Reflection;
using Microsoft.EntityFrameworkCore;
using NLog;
using NLog.Config;
using NLog.Web;
using Npgsql;
using Pelican.Contracts.Profiles;
using Pelican.Logger;
using Pelican.Storage.Database;
using Pelican.Storage.Extensions;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;

namespace Pelican.Users;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        
        var connectionString = Environment.GetEnvironmentVariable("PELICAN_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = builder.Configuration.GetConnectionString("PostgreSQL") 
                               ?? throw new NpgsqlException("Postgresql connection string not found.");
        }
        
        // Добавляем логгирование.
        builder.Logging.ClearProviders();
        builder.Host.UseNLogWithPostgresql(connectionString, Assembly.GetExecutingAssembly().GetName().Name ?? string.Empty);
        
        // Add services to the container.
        builder.Services.AddDatabase(connectionString);
        builder.Services.AddScoped<DbContext, PelicanDb>();
        builder.Services.AddScoped<IRepository<User>, Repository<User>>();

        builder.Services.AddAutoMapper(typeof(UserProfile).Assembly);
        builder.Services.AddMediatR(opt =>
        {
            opt.RegisterServicesFromAssembly(typeof(Program).Assembly);
        });   
        
        // Настройка CORS.
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("CorsPolicy", builder =>
            {
                builder.AllowAnyOrigin()
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });
        
        builder.Services.AddControllers();
        // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        
        var app = builder.Build();

        // Выполняем миграции.
        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetService<PelicanDb>();
            dbContext?.Database.Migrate();
        }

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.UseAuthorization();
        app.MapControllers();
        app.Run();
    }
}