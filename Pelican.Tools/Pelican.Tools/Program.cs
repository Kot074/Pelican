using Serilog;
using Serilog.Events;
using Pelican.Tools;
using Pelican.Tools.Services.LogService;

// Настраиваем Serilog
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{CorrelationId}] {SourceContext} - {Message:lj}{NewLine}{Exception}]")
    .WriteTo.File(
        "Logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{CorrelationId}] {SourceContext} - {Message:lj}{NewLine}{Exception}",
        fileSizeLimitBytes: 10 * 1024 * 1024,
        rollOnFileSizeLimit: true,
        shared: true)
    .CreateLogger();

try
{
    Log.Information("Starting Pelican.Tools service");
    
    var builder = WebApplication.CreateBuilder(args);
    builder.WebHost.UseUrls("http://+:7405");

    // Подключаем Serilog к DI
    builder.Host.UseSerilog();
    builder.Services.AddSingleton(Serilog.Log.Logger);

    builder.Services.AddScoped<ApiDiagnosticsActionFilter>();
    builder.Services.AddControllers(options => options.Filters.AddService<ApiDiagnosticsActionFilter>());
    builder.Services.Configure<AppSettings>(builder.Configuration.GetSection("AppSettings"));
    builder.Services.AddSingleton<ILogService, LogService>();
    builder.Services.AddOpenApi();
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddHttpClient("VectorFTPProxy", client =>
    {
        var baseUrl = builder.Configuration["VectorFTPProxyService:BaseUrl"]
            ?? "http://pelican-vector-ftp-proxy:7403";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(300);
    });
    builder.Services.AddHttpClient("VectorMySQLProxy", client =>
    {
        var baseUrl = builder.Configuration["VectorMySQLProxyService:BaseUrl"]
            ?? "http://vector-mysql-proxy:7401";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(300);
    });
    builder.Services.AddHttpClient("UsersService", client =>
    {
        var baseUrl = builder.Configuration["UsersService:BaseUrl"] ?? "http://pelican-users:7400";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(30);
    });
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

    Log.Information("Application initialized");

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.UseCors("PelicanPolicy");
    app.UseMiddleware<JwtAuthorizationMiddleware>();
    app.MapControllers();

    Log.Information("Application ready - listening on http://+:7405");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
