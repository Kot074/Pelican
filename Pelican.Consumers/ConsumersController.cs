using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Pelican.Consumers.Contracts;

namespace Pelican.Consumers;

[ApiController]
[Route("api/consumers")]
public sealed class ConsumersController(IHttpClientFactory clients, ILogger<ConsumersController> logger) : ControllerBase
{
    private const string ProxyPath = "/api/pelican-data/consumers";

    [HttpGet]
    public Task<IActionResult> List([FromQuery] string? search, CancellationToken cancellationToken) =>
        ForwardAsync(HttpMethod.Get, ProxyPath + QueryString.Create("search", search ?? string.Empty), null, null, cancellationToken);

    [HttpGet("page")]
    public Task<IActionResult> Page([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var query = QueryString.Create("search", search ?? string.Empty)
            .Add("page", page.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Add("pageSize", pageSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return ForwardAsync(HttpMethod.Get, ProxyPath + "/page" + query, null, null, cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        ForwardAsync(HttpMethod.Get, $"{ProxyPath}/{id}", id, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create(ConsumerCard card, CancellationToken cancellationToken) =>
        ForwardAsync(HttpMethod.Post, ProxyPath, null, card, cancellationToken);

    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, ConsumerCard card, CancellationToken cancellationToken) =>
        ForwardAsync(HttpMethod.Put, $"{ProxyPath}/{id}", id, card, cancellationToken);

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ForwardAsync(HttpMethod.Delete, $"{ProxyPath}/{id}", id, null, cancellationToken);

    private async Task<IActionResult> ForwardAsync(
        HttpMethod method, string path, Guid? id, ConsumerCard? card, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = AuthenticationHeaderValue.Parse(Request.Headers.Authorization.ToString());
        if (card is not null)
        {
            request.Content = JsonContent.Create(card);
        }

        try
        {
            using var response = await clients.CreateClient("ProxyService").SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status == StatusCodes.Status201Created && response.Headers.Location is { } location &&
                Guid.TryParse(location.OriginalString.Split('/').Last(), out var createdId))
            {
                id = createdId;
                Response.Headers.Location = $"/api/consumers/{createdId}";
            }

            logger.LogInformation("Consumer operation {Method} completed with {Status}, ConsumerId={ConsumerId}, TraceId={TraceId}",
                method.Method, status, id, HttpContext.TraceIdentifier);
            if (status >= 500)
            {
                return Problem(statusCode: StatusCodes.Status502BadGateway);
            }

            if (status == StatusCodes.Status204NoContent)
            {
                return NoContent();
            }

            return new ContentResult
            {
                StatusCode = status,
                ContentType = response.Content.Headers.ContentType?.ToString(),
                Content = await response.Content.ReadAsStringAsync(cancellationToken)
            };
        }
        catch (Exception exception) when (
            exception is HttpRequestException ||
            exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError("Consumer operation {Method} failed with {ErrorType}, ConsumerId={ConsumerId}, TraceId={TraceId}",
                method.Method, exception.GetType().Name, id, HttpContext.TraceIdentifier);
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
