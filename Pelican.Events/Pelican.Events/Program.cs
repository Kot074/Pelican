using Microsoft.EntityFrameworkCore;
using Pelican.Events.Common;
using Pelican.Events.Data;
using Pelican.Events.Models;
using Pelican.Events.Services;
using Pelican.Events.Services.LogService;
using Serilog;

namespace Pelican.Events;

public class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine("[STARTUP] Application starting...");
        
        try
        {
            Log.Logger = new LoggerConfiguration()
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File(
                    Path.Combine("Logs", "log-.txt"),
                    rollingInterval: Serilog.RollingInterval.Day,
                    retainedFileCountLimit: 30)
                .CreateLogger();

            Console.WriteLine("[STARTUP] Logger configured");

            var builder = WebApplication.CreateBuilder(args);

            Console.WriteLine("[STARTUP] WebApplication builder created");

            // Serilog
            builder.Host.UseSerilog();

            // CORS - PelicanPolicy (как в Users-сервисе)
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("PelicanPolicy", policy =>
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyMethod()
                          .AllowAnyHeader();
                });
            });

            // JWT Bearer Authentication — not used, we use custom middleware
            builder.Services.AddAuthentication("Bearer");

            // HttpClient для VectorMySQLProxy
            builder.Services.AddHttpClient("VectorMySQLProxy", client =>
            {
                var baseUrl = builder.Configuration["VectorMySQLProxyService:BaseUrl"];
                if (string.IsNullOrEmpty(baseUrl))
                    baseUrl = "http://vector-mysql-proxy:7401";
                client.BaseAddress = new Uri(baseUrl);
                client.Timeout = TimeSpan.FromSeconds(300);
            });

            // HttpClient для UsersService
            builder.Services.AddHttpClient("UsersService", client =>
            {
                var baseUrl = builder.Configuration["UsersService:BaseUrl"];
                if (string.IsNullOrEmpty(baseUrl))
                    baseUrl = "http://pelican-users:7400";
                client.BaseAddress = new Uri(baseUrl);
                client.Timeout = TimeSpan.FromSeconds(300);
            });

            // HttpClient для VectorFTPProxy
            builder.Services.AddHttpClient("VectorFTPProxy", client =>
            {
                var baseUrl = builder.Configuration["VectorFTPProxyService:BaseUrl"];
                if (string.IsNullOrEmpty(baseUrl))
                    baseUrl = "http://pelican-vector-ftp-proxy:7403";
                client.BaseAddress = new Uri(baseUrl);
                client.Timeout = TimeSpan.FromSeconds(300);
            });

            // FTP Settings
            builder.Services.Configure<FtpSettings>(builder.Configuration.GetSection(FtpSettings.SectionName));

            // FTP Upload Service
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<IFtpUploadService, FtpUploadService>();

            // OpenAPI / Swagger
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new()
                {
                    Title = "Pelican.Events API",
                    Version = "v1",
                    Description = "Event management service for Pelican platform"
                });
            });
            
            // Controllers with global validation filter
            builder.Services.AddControllers(options =>
            {
                options.Filters.Add<ValidationFilterAttribute>();
            }).AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
                options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
            });

            // AuthService
            builder.Services.AddSingleton<IJwtValidationService, JwtValidationService>();
            builder.Services.AddSingleton<ILogService, LogService>();
            
            // Proxy Exception Handler
            builder.Services.AddScoped<IProxyExceptionHandler, ProxyExceptionHandler>();
            
            // Authorization
            builder.Services.AddAuthorization();

            Console.WriteLine("[STARTUP] Services configured");

            // PostgreSQL DbContext
            var postgresConnection = Environment.GetEnvironmentVariable("POSTGRESQL_CONNECTION_STRING")
                ?? builder.Configuration.GetConnectionString("PostgreSQL");

            if (!string.IsNullOrEmpty(postgresConnection))
            {
                builder.Services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseNpgsql(postgresConnection));
            }

            var app = builder.Build();

            // Apply database migrations
            if (!string.IsNullOrEmpty(postgresConnection))
            {
                var scopeFactory = app.Services.GetRequiredService<IServiceScopeFactory>();
                using (var scope = scopeFactory.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    db.Database.MigrateAsync().GetAwaiter().GetResult();
                    Console.WriteLine("[STARTUP] Database migrations applied");
                }
            }

            // Middleware pipeline
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI(c =>
                {
                    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Pelican.Events API v1");
                });
            }

            app.UseCors("PelicanPolicy");
            
            if (!app.Environment.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }
            
            // Custom JWT middleware (like in Banners service)
            app.UseMiddleware<JwtAuthorizationMiddleware>();
            app.UseAuthorization();
            app.MapControllers();

            Console.WriteLine("[STARTUP] Middleware configured");
            Console.WriteLine($"[STARTUP] Environment: {app.Environment.EnvironmentName}");
            Console.WriteLine("[STARTUP] Starting to run...");

            Log.Information("Starting Pelican.Events service");
            app.Run();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] {ex}");
            Log.Fatal(ex, "Host terminated unexpectedly");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}

