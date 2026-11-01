using Microsoft.EntityFrameworkCore;
using Pelican.Banners.Services.BannersService;
using Pelican.Banners.Services.FileNameService;
using Pelican.Banners.Services.ArchiveService;
using Pelican.Banners.Services.ProxyService;
using Pelican.Banners.DTOs;
using Pelican.Events.Common;
using Pelican.Events.Data;
using Pelican.Events.Models;
using Pelican.Events.Services;
using Pelican.Events.Services.LogService;
using Pelican.EventEditor.Common;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://+:7406");

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        Path.Combine(builder.Configuration["AppSettings:LogFilePath"] ?? "Logs", "log-.txt"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} - {Message:lj}{NewLine}{Exception}",
        shared: true)
    .CreateLogger();

builder.Host.UseSerilog();
builder.Services.AddSingleton(Log.Logger);

builder.Services.AddCors(options => options.AddPolicy("PelicanPolicy", policy =>
    policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("ProxyService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ProxyService:BaseUrl"] ?? "http://pelican-proxy:7401");
    client.Timeout = TimeSpan.FromSeconds(300);
});
builder.Services.AddHttpClient("UsersService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["UsersService:BaseUrl"] ?? "http://pelican-users:7400");
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.Configure<ProxyServiceOptions>(builder.Configuration.GetSection("ProxyService"));
builder.Services.Configure<ProxyFileServiceOptions>(builder.Configuration.GetSection("ProxyService"));
builder.Services.Configure<FtpSettings>(builder.Configuration.GetSection(FtpSettings.SectionName));

builder.Services.AddSingleton<ILogService, LogService>();
builder.Services.AddSingleton<Serilog.ILogger>(Log.Logger);
builder.Services.AddSingleton<IFileNameService, FileNameService>();
builder.Services.AddSingleton<IProxyFileService, ProxyFileService>();
builder.Services.AddScoped<IBannersService, BannersService>();
builder.Services.AddScoped<IArchiveService, ArchiveService>();
builder.Services.AddScoped<IFtpUploadService, FtpUploadService>();
builder.Services.AddScoped<IProxyExceptionHandler, ProxyExceptionHandler>();

var postgresConnection = Environment.GetEnvironmentVariable("POSTGRESQL_CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("PostgreSQL");
if (!string.IsNullOrWhiteSpace(postgresConnection))
{
    builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(postgresConnection));
}

if (string.IsNullOrWhiteSpace(builder.Configuration["UsersService:BaseUrl"]))
{
    throw new InvalidOperationException("UsersService:BaseUrl must be configured so protected API routes can validate bearer tokens.");
}

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidationFilterAttribute>();
}).AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});
builder.Services.AddOpenApi();

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(postgresConnection))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
}

app.UseCors("PelicanPolicy");
app.UseMiddleware<JwtAuthorizationMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapControllers();

try
{
    Log.Information("Starting Pelican.EventEditor on port 7406");
    await app.RunAsync();
}
finally
{
    await Log.CloseAndFlushAsync();
}