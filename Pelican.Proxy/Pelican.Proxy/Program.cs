using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.Common;
using Pelican.Proxy.Data;
using Pelican.Proxy.Services.AuthService;
using Pelican.Proxy.Services.BannersService;
using Pelican.Proxy.Services.CategoriesService;
using Pelican.Proxy.Services.ContentService;
using Pelican.Proxy.Services.EventsService;
using Pelican.Proxy.Services.LogService;
using Pelican.Proxy.Services.SectionsService;
using Pelican.Proxy.Ftp.Services.FtpService;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://+:7401");

// Configure Serilog for file logging
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Host.UseSerilog();

// Add MySQL DbContext
builder.Services.AddDbContext<ProxyDbContext>(options =>
    options.UseMySQL(
        builder.Configuration.GetConnectionString("MySQL")
        ?? throw new InvalidOperationException("ConnectionStrings:MySQL is required.")));

builder.Services.Configure<FtpServiceOptions>(builder.Configuration.GetSection("FtpService"));
builder.Services.AddSingleton<IFtpService, FtpService>();

// Configure Users service options
builder.Services.Configure<UsersServiceOptions>(
    builder.Configuration.GetSection("UsersService"));

// Add HttpClient for Users service
builder.Services.AddHttpClient("UsersService", client =>
{
    var baseUrl = builder.Configuration["UsersService:BaseUrl"];
    if (string.IsNullOrEmpty(baseUrl))
    {
        baseUrl = "http://pelican-users:7400";
    }
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(300);
});

// Register JWT validation service
builder.Services.AddSingleton<IJwtValidationService, JwtValidationService>();

// Configure App Settings
builder.Services.Configure<AppSettings>(
    builder.Configuration.GetSection("AppSettings"));

// Register LogService
builder.Services.AddSingleton<ILogService, LogService>();

// Register EventsService
builder.Services.AddScoped<IEventsService, EventsService>();

// Register BannersService
builder.Services.AddScoped<IBannersService, BannersService>();

// Register ContentService
builder.Services.AddScoped<IContentService, ContentService>();

// Register SectionsService
builder.Services.AddScoped<ISectionsService, SectionsService>();

// Register CategoriesService
builder.Services.AddScoped<ICategoriesService, CategoriesService>();

// Register Serilog logger for middleware
builder.Services.AddSingleton<Serilog.ILogger>(Log.Logger);

// Add services to the container.
builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Configure CORS policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("PelicanPolicy", builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseSerilogRequestLogging();
// HTTPS redirection disabled for containerized deployment
// app.UseHttpsRedirection();

// CORS middleware
app.UseCors("PelicanPolicy");

// Use custom JWT authorization middleware
app.UseMiddleware<JwtAuthorizationMiddleware>();

app.UseAuthorization();
app.MapControllers();

app.Run();

