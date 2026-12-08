using System.Globalization;
using System.Reflection;
using Pelican.Consumers;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://+:7407");
var logDirectory = Path.GetFullPath(builder.Configuration["AppSettings:LogFilePath"] ?? "Logs/Consumers");
builder.Host.UseSerilog((_, logger) => logger
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .WriteTo.File(Path.Combine(logDirectory, "log-.txt"), rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30, shared: true,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [TraceId={TraceId}] {Message:lj}{NewLine}{Exception}"));

builder.Services.AddControllers();
builder.Services.AddHttpClient("UsersService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["UsersService:BaseUrl"] ?? "http://pelican-users:7400");
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient("ProxyService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ProxyService:BaseUrl"] ?? "http://pelican-proxy:7401");
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var app = builder.Build();
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "Consumers handled {RequestMethod} with {StatusCode} in {Elapsed:0.0} ms";
});
app.UseMiddleware<JwtAuthorizationMiddleware>();
app.MapControllers();
app.MapGet("/api/info", () => new
{
    name = "Pelican.Consumers",
    version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
    description = "Управление клиентами",
    timestamp = DateTimeOffset.UtcNow
});
app.MapGet("/api/info/logs/{date}", (string date) =>
{
    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
    {
        return Results.BadRequest();
    }

    var name = $"log-{parsed.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.txt";
    var path = Path.Combine(logDirectory, name);
    return File.Exists(path)
        ? Results.File(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), "text/plain", name)
        : Results.NotFound();
});
await app.RunAsync();
