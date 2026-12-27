using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://+:7408");
var logDirectory = Path.GetFullPath(builder.Configuration["AppSettings:LogFilePath"] ?? "Logs/Conferences");
builder.Host.UseSerilog((_, logger) => logger
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .WriteTo.File(Path.Combine(logDirectory, "log-.txt"), rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30, shared: true,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [TraceId={TraceId}] {Message:lj}{NewLine}{Exception}"));

builder.Services.AddHttpClient("UsersService", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["UsersService:BaseUrl"] ?? "http://pelican-users:7400");
    client.Timeout = TimeSpan.FromSeconds(5);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var proxyAddress = new Uri(builder.Configuration["ProxyService:BaseUrl"] ?? "http://pelican-proxy:7401");
builder.Services.AddHttpClient("Proxy", client =>
{
    client.BaseAddress = proxyAddress;
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddHttpClient("ConferencePdfProxy", client =>
{
    client.BaseAddress = proxyAddress;
    client.Timeout = TimeSpan.FromSeconds(90);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var app = builder.Build();
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "Conferences handled {RequestMethod} with {StatusCode} in {Elapsed:0.0} ms";
});
app.MapGet("/api/info", () => Results.Ok(new { name = "Pelican.Conferences" }));
app.MapGet("/api/info/logs/{date}", (HttpContext context, IHttpClientFactory clients, string date) =>
    DownloadLogAsync(context, clients, logDirectory, date));
var conferences = app.MapGroup("/api/conferences");
conferences.MapGet("/refunds", (HttpContext context, IHttpClientFactory clients) => Forward(context, clients, "/refunds"));
conferences.MapGet("/refunds/pdf", (HttpContext context, IHttpClientFactory clients) => Forward(context, clients, "/refunds/pdf"));
conferences.MapGet("/refunds/next-number", (HttpContext context, IHttpClientFactory clients) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Forward(context, clients, "/refunds/next-number");
});
conferences.MapPut("/refunds/{id:guid}", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/refunds/{id}"));
conferences.MapDelete("/refunds/{id:guid}", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/refunds/{id}"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/refunds", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/refunds"));
conferences.MapGet("/templates/paper-receipt", (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/paper-receipt"));
conferences.MapPut("/templates/paper-receipt", (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/paper-receipt"));
conferences.MapMethods("/templates/certificate", ["GET", "PUT"], (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/certificate"));
conferences.MapMethods("/templates/agreement", ["GET", "PUT"], (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/agreement"));
conferences.MapGet("/templates/payment-notification", (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/payment-notification"));
conferences.MapPut("/templates/payment-notification", (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/payment-notification"));
conferences.MapMethods("/templates/refund-notification", ["GET", "PUT"], (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/templates/refund-notification"));
conferences.MapMethods("/template-fields", ["GET", "POST"], (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/template-fields"));
conferences.MapMethods("/template-fields/{id:guid}", ["PUT", "DELETE"], (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/template-fields/{id}"));
conferences.MapGet("", (HttpContext context, IHttpClientFactory clients) => Forward(context, clients, ""));
conferences.MapGet("/by-banner/{bannerId:guid}", (HttpContext context, IHttpClientFactory clients, Guid bannerId) =>
    Forward(context, clients, $"/by-banner/{bannerId}"));
conferences.MapGet("/{id:guid}", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/{id}"));
conferences.MapPost("", (HttpContext context, IHttpClientFactory clients) => Forward(context, clients, ""));
conferences.MapPut("/{id:guid}", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/{id}"));
conferences.MapDelete("/{id:guid}", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/{id}"));
conferences.MapPut("/{id:guid}/status", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/{id}/status"));
conferences.MapGet("/{id:guid}/papers", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/{id}/papers"));
conferences.MapGet("/{id:guid}/participant-emails", (HttpContext context, IHttpClientFactory clients, Guid id) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Forward(context, clients, $"/{id}/participant-emails");
});
conferences.MapGet("/{id:guid}/mailing-labels", (HttpContext context, IHttpClientFactory clients, Guid id) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Forward(context, clients, $"/{id}/mailing-labels");
});
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/certificate", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/certificate"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/certificate/pdf", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/certificate/pdf", "ConferencePdfProxy"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/certificate/docx", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/certificate/docx", "ConferencePdfProxy"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/agreement/pdf", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/agreement/pdf", "ConferencePdfProxy"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/agreement/docx", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/agreement/docx", "ConferencePdfProxy"));
conferences.MapGet("/{id:guid}/papers/{paperId:guid}/receipt", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/receipt"));
conferences.MapGet("/{id:guid}/papers/{paperId:guid}/receipt/document", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/receipt/document"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/receipt/send", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/receipt/send"));
conferences.MapMethods("/{id:guid}/papers/{paperId:guid}/payment", ["POST", "DELETE"],
    (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
        Forward(context, clients, $"/{id}/papers/{paperId}/payment"));
conferences.MapPost("/{id:guid}/papers", (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/{id}/papers"));
conferences.MapPut("/{id:guid}/papers/{paperId:guid}", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}"));
conferences.MapDelete("/{id:guid}/papers/{paperId:guid}", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}"));
await app.RunAsync();

static async Task<IResult> DownloadLogAsync(
    HttpContext context, IHttpClientFactory clients, string logDirectory, string date)
{
    if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization)
        || !authorization.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
        || string.IsNullOrWhiteSpace(authorization.Parameter))
    {
        return Results.Unauthorized();
    }

    try
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Login/me");
        request.Headers.Authorization = authorization;
        using var response = await clients.CreateClient("UsersService")
            .SendAsync(request, context.RequestAborted);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return Results.StatusCode((int)response.StatusCode);
        }

        if (!response.IsSuccessStatusCode)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var user = await response.Content.ReadFromJsonAsync<DiagnosticUser>(context.RequestAborted);
        if (user?.Role != "Admin")
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
    }
    catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested &&
        exception is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException
            or NotSupportedException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
    {
        return Results.BadRequest();
    }

    var fileName = $"log-{day.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.txt";
    try
    {
        var stream = new FileStream(Path.Combine(logDirectory, fileName), FileMode.Open,
            FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Results.File(stream, "text/plain", fileName);
    }
    catch (IOException exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
    {
        return Results.NotFound();
    }
}

static async Task Forward(HttpContext context, IHttpClientFactory clients, string suffix, string clientName = "Proxy")
{
    if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var authorization)
        || !authorization.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
        || string.IsNullOrWhiteSpace(authorization.Parameter))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method),
        "/api/pelican-data/conferences" + suffix + context.Request.QueryString);
    request.Headers.Authorization = authorization;
    if (context.Request.Headers.TryGetValue("Idempotency-Key", out var attemptKey))
        request.Headers.TryAddWithoutValidation("Idempotency-Key", attemptKey.AsEnumerable());
    if (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method))
    {
        request.Content = new StreamContent(context.Request.Body);
        if (MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var mediaType))
            request.Content.Headers.ContentType = mediaType;
    }

    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ConferenceProxy");
    try
    {
        using var response = await clients.CreateClient(clientName).SendAsync(request, context.RequestAborted);
        if ((int)response.StatusCode >= 500)
        {
            logger.LogWarning("Proxy returned {StatusCode} for {Method} on {Route}",
                (int)response.StatusCode, context.Request.Method, (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText);
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            return;
        }
        context.Response.StatusCode = (int)response.StatusCode;
        if (response.StatusCode == HttpStatusCode.NoContent)
            return;

        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        if (response.Content.Headers.ContentDisposition is { } disposition)
            context.Response.Headers.ContentDisposition = disposition.ToString();
        await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }
    catch (Exception error) when (!context.RequestAborted.IsCancellationRequested &&
        error is HttpRequestException or OperationCanceledException)
    {
        logger.LogWarning("Proxy request failed with {ErrorType} for {Method} on {Route}",
            error.GetType().Name, context.Request.Method, (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText);
        if (context.Response.HasStarted) throw;
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    }
}

internal sealed record DiagnosticUser(string Role);
