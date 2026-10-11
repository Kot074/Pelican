using Pelican.Banners.Common;
using Pelican.Banners.Services.ArchiveService;
using Pelican.Banners.Services.AuthService;
using Pelican.Banners.Services.BannersService;
using Pelican.Banners.Services.FTPVectorProxyService;
using Pelican.Banners.Services.FileNameService;
using Pelican.Banners.Services.LogService;
using Serilog;
using Serilog.Events;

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
    Log.Information("Starting Pelican.Banners service");
    
    var builder = WebApplication.CreateBuilder(args);
    builder.WebHost.UseUrls("http://+:7402");

    // Подключаем Serilog к DI
    builder.Host.UseSerilog();
    builder.Services.AddSingleton(Serilog.Log.Logger);

    builder.Services.Configure<VectorMySQLProxyOptions>(
        builder.Configuration.GetSection("VectorMySQLProxyService"));

    builder.Services.Configure<UsersServiceOptions>(
        builder.Configuration.GetSection("UsersService"));

    builder.Services.AddHttpClient("VectorMySQLProxy", client =>
    {
        var baseUrl = builder.Configuration["VectorMySQLProxyService:BaseUrl"];
        if (string.IsNullOrEmpty(baseUrl))
            baseUrl = "http://vector-mysql-proxy:7401";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(300);
    });

    builder.Services.AddHttpClient("UsersService", client =>
    {
        var baseUrl = builder.Configuration["UsersService:BaseUrl"];
        if (string.IsNullOrEmpty(baseUrl))
            baseUrl = "http://pelican-users:7400";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(300);
    });

    builder.Services.AddHttpClient("FTPVectorProxy", client =>
    {
        var baseUrl = builder.Configuration["FTPVectorProxyService:BaseUrl"];
        if (string.IsNullOrEmpty(baseUrl))
            baseUrl = "http://vector-ftp-proxy:7403";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(300);
    });

    builder.Services.AddSingleton<IJwtValidationService, JwtValidationService>();
    builder.Services.Configure<AppSettings>(builder.Configuration.GetSection("AppSettings"));
    builder.Services.Configure<FTPVectorProxyOptions>(
        builder.Configuration.GetSection("FTPVectorProxyService"));
    builder.Services.AddSingleton<ILogService, LogService>();
    builder.Services.AddScoped<IBannersService, BannersService>();
    builder.Services.AddSingleton<IFileNameService, FileNameService>();
    builder.Services.AddSingleton<IFTPVectorProxyService, FTPVectorProxyService>();
    builder.Services.AddScoped<IArchiveService, ArchiveService>();
    builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
    builder.Services.AddAuthentication();
    builder.Services.AddAuthorization();
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("PelicanPolicy", builder =>
        {
            builder.AllowAnyOrigin()
                   .AllowAnyMethod()
                   .AllowAnyHeader();
        });
    });
    builder.Services.AddControllers();
    builder.Services.AddOpenApi();
    builder.Services.AddHttpContextAccessor();

    var app = builder.Build();

    Log.Information("Application initialized");

    // Добавляем middleware для логирования запросов
    app.UseMiddleware<ErrorHandlingMiddleware>();
    app.UseMiddleware<RequestLoggingMiddleware>();
    
    app.UseCors("PelicanPolicy");
    app.UseMiddleware<JwtAuthorizationMiddleware>();
    app.UseAuthorization();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.MapControllers();

    Log.Information("Application ready - listening on http://+:7402");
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

