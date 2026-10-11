using Pelican.VectorFTPProxy.Common;
using Pelican.VectorFTPProxy.Services.AuthService;
using Pelican.VectorFTPProxy.Services.FtpService;
using Pelican.VectorFTPProxy.Services.LogService;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(7403);
});

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Host.UseSerilog();

// Configure FTP service options
builder.Services.Configure<FtpServiceOptions>(
    builder.Configuration.GetSection("FtpService"));

// Configure Users service options
builder.Services.Configure<UsersServiceOptions>(
    builder.Configuration.GetSection("UsersService"));

// Configure App settings
builder.Services.Configure<AppSettings>(
    builder.Configuration.GetSection("AppSettings") ??
    builder.Configuration.GetSection("Logging"));

// Register HttpClient for Users service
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

// Register services
builder.Services.AddSingleton<IFtpService, FtpService>();
builder.Services.AddSingleton<ILogService, LogService>();
builder.Services.AddSingleton<IJwtValidationService, JwtValidationService>();
builder.Services.AddSingleton<Serilog.ILogger>(Log.Logger);

// Add services to the container
builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();

// Configure CORS (аналогично Pelican.Users)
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

// Configure the HTTP request pipeline
app.UseStaticFiles();
app.UseCors("PelicanPolicy");
app.UseSerilogRequestLogging();
app.UseMiddleware<JwtAuthorizationMiddleware>();

// В Development режиме аутентификация отключается (аналогично Pelican.Users)
if (!app.Environment.IsDevelopment())
{
    app.UseAuthentication();
}
app.UseAuthorization();

app.MapControllers();

try
{
    Log.Information("Starting Pelican VectorFTPProxy service");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Pelican VectorFTPProxy terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

