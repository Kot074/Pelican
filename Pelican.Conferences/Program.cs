using System.Net.Http.Headers;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://+:7408");
builder.Services.AddHttpClient("Proxy", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ProxyService:BaseUrl"] ?? "http://pelican-proxy:7401");
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var app = builder.Build();
app.MapGet("/api/info", () => Results.Ok(new { name = "Pelican.Conferences" }));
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
conferences.MapMethods("/template-fields", ["GET", "POST"], (HttpContext context, IHttpClientFactory clients) =>
    Forward(context, clients, "/template-fields"));
conferences.MapMethods("/template-fields/{id:guid}", ["PUT", "DELETE"], (HttpContext context, IHttpClientFactory clients, Guid id) =>
    Forward(context, clients, $"/template-fields/{id}"));
conferences.MapGet("", (HttpContext context, IHttpClientFactory clients) => Forward(context, clients, ""));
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
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/certificate", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/certificate"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/certificate/pdf", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/certificate/pdf"));
conferences.MapPost("/{id:guid}/papers/{paperId:guid}/agreement/pdf", (HttpContext context, IHttpClientFactory clients, Guid id, Guid paperId) =>
    Forward(context, clients, $"/{id}/papers/{paperId}/agreement/pdf"));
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

static async Task Forward(HttpContext context, IHttpClientFactory clients, string suffix)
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
    if (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method))
    {
        request.Content = new StreamContent(context.Request.Body);
        if (MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var mediaType))
            request.Content.Headers.ContentType = mediaType;
    }

    try
    {
        using var response = await clients.CreateClient("Proxy").SendAsync(request, context.RequestAborted);
        if ((int)response.StatusCode >= 500)
        {
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            return;
        }
        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        if (response.Content.Headers.ContentDisposition is { } disposition)
            context.Response.Headers.ContentDisposition = disposition.ToString();
        await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }
    catch (Exception error) when (!context.RequestAborted.IsCancellationRequested &&
        error is HttpRequestException or OperationCanceledException)
    {
        if (context.Response.HasStarted) throw;
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    }
}
