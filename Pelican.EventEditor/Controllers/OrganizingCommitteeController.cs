using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Pelican.Tools.Models;

namespace Pelican.Tools.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class OrganizingCommitteeController(IHttpClientFactory httpClientFactory, ILogger<OrganizingCommitteeController> logger) : ControllerBase
{
    private const int CategoryId = 308;
    private const int MaximumFileSize = 25 * 1024 * 1024;
    private const string UploadDirectory = "/images/pelican/organizing_commitee/";
    private const string DownloadImageUrl = "http://векторнауки.рф/images/dw.jpg";
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".apng", ".avif", ".bmp", ".gif", ".ico", ".jpeg", ".jpg", ".png", ".svg", ".tif", ".tiff", ".webp"
    };

    private readonly HttpClient _mysqlClient = httpClientFactory.CreateClient("ProxyService");
    private readonly HttpClient _ftpClient = httpClientFactory.CreateClient("ProxyService");

    [HttpGet("documents")]
    public async Task<IActionResult> GetDocuments(CancellationToken cancellationToken)
    {
        using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/content?catid={CategoryId}&state=1", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        var documents = await response.Content.ReadFromJsonAsync<List<OrganizingCommitteeDocumentContentDto>>(cancellationToken: cancellationToken) ?? [];

        var result = documents
            .Where(item => item.Catid == CategoryId)
            .DistinctBy(item => item.Id)
            .OrderByDescending(item => item.Id)
            .Select(item => new OrganizingCommitteeDocumentDto(item.Id, item.Title, GetDocumentUrl(item.IntroText) ?? string.Empty))
            .ToList();

        return Ok(result);
    }

    [HttpPost("documents")]
    public async Task<IActionResult> CreateDocument([FromBody] OrganizingCommitteeDocumentRequest request, CancellationToken cancellationToken)
    {
        if (!IsValid(request))
        {
            return BadRequest(new { error = "Необходимо указать название (не более 500 символов) и URL" });
        }

        var title = request.Title.Trim();
        var html = BuildDocumentHtml(request.Url);
        using var response = await SendMysqlAsync(HttpMethod.Post, "/api/content", cancellationToken,
            new OrganizingCommitteeDocumentCreateDto(title, html, CategoryId));
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        var created = await response.Content.ReadFromJsonAsync<OrganizingCommitteeDocumentContentDto>(cancellationToken: cancellationToken);
        if (created is null)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Хранилище вернуло некорректный ответ" });
        }

        return Created($"/api/OrganizingCommittee/documents/{created.Id}", new OrganizingCommitteeDocumentDto(created.Id, created.Title, request.Url));
    }

    [HttpPut("documents/{id:int}")]
    public async Task<IActionResult> UpdateDocument(int id, [FromBody] OrganizingCommitteeDocumentRequest request, CancellationToken cancellationToken)
    {
        if (id <= 0 || !IsValid(request))
        {
            return BadRequest(new { error = "Необходимо указать корректный ID, название (не более 500 символов) и URL" });
        }

        var existing = await GetDocumentAsync(id, cancellationToken);
        if (existing.Result is not null)
        {
            return existing.Result;
        }

        var title = request.Title.Trim();
        using var response = await SendMysqlAsync(HttpMethod.Put, $"/api/content/{id}", cancellationToken,
            new OrganizingCommitteeDocumentUpdateDto(title, BuildDocumentHtml(request.Url)));
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        return Ok(new OrganizingCommitteeDocumentDto(id, title, request.Url));
    }

    [HttpDelete("documents/{id:int}")]
    public async Task<IActionResult> DeleteDocument(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new { error = "Необходимо указать корректный ID" });
        }

        var existing = await GetDocumentAsync(id, cancellationToken);
        if (existing.Result is not null)
        {
            return existing.Result;
        }

        using var response = await SendMysqlAsync(HttpMethod.Delete, $"/api/content/{id}", cancellationToken);
        return response.IsSuccessStatusCode ? NoContent() : await MapProxyErrorAsync(response, cancellationToken);
    }

    [HttpPost("document-file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumFileSize)]
    public async Task<IActionResult> UploadDocumentFile([FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "Необходимо передать непустой файл" });
        }

        if (file.Length > MaximumFileSize)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = "Максимальный размер файла — 25 MiB" });
        }

        var path = $"{UploadDirectory}{NormalizeFileName(file.FileName)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/files?path={Uri.EscapeDataString(path)}")
        {
            Content = new StreamContent(file.OpenReadStream())
        };
        AddAuthorization(request);

        using var response = await _ftpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        return Ok(new OrganizingCommitteeDocumentUploadResponse(path));
    }

    private async Task<(OrganizingCommitteeDocumentContentDto? Content, IActionResult? Result)> GetDocumentAsync(int id, CancellationToken cancellationToken)
    {
        using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/content/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return (null, NotFound(new { error = "Документ не найден" }));
        }

        if (!response.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(response, cancellationToken));
        }

        var content = await response.Content.ReadFromJsonAsync<OrganizingCommitteeDocumentContentDto>(cancellationToken: cancellationToken);
        return content is null || content.Catid != CategoryId
            ? (null, NotFound(new { error = "Документ не найден" }))
            : (content, null);
    }

    private async Task<HttpResponseMessage> SendMysqlAsync(HttpMethod method, string endpoint, CancellationToken cancellationToken, object? body = null)
    {
        var request = new HttpRequestMessage(method, endpoint);
        AddAuthorization(request);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _mysqlClient.SendAsync(request, cancellationToken);
    }

    private void AddAuthorization(HttpRequestMessage request)
    {
        if (Request.Headers.TryGetValue("Authorization", out var authorization))
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization.ToString());
        }
    }

    private async Task<IActionResult> MapProxyErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        logger.LogWarning("Pelican.Proxy organizing committee request failed with HTTP {StatusCode} TraceId={TraceId}",
            (int)response.StatusCode,
            System.Diagnostics.Activity.Current?.TraceId.ToString());
        return StatusCode((int)response.StatusCode, new { error = "Ошибка при обращении к прокси-сервису" });
    }

    private static bool IsValid(OrganizingCommitteeDocumentRequest request) =>
        !string.IsNullOrWhiteSpace(request.Title) && request.Title.Trim().Length <= 500;

    private static string BuildDocumentHtml(string url)
    {
        var encodedUrl = WebUtility.HtmlEncode(url);
        return IsImageUrl(url)
            ? $"<p style=\"text-align: center;\"><img src=\"{encodedUrl}\" border=\"0\" width=\"800\" height=\"1124\" style=\"vertical-align: middle; border: 0;\" /></p>"
            : $"<p><a href=\"{encodedUrl}\" target=\"_blank\"><span style=\"line-height: 15.8079996109009px;\">Скачать</span><span style=\"line-height: 1.3em;\"><img src=\"{DownloadImageUrl}\" border=\"0\" alt=\"Скачать\" /></span></a></p>";
    }

    private static bool IsImageUrl(string url)
    {
        var path = url.Split('?', '#')[0];
        var extension = Path.GetExtension(path);
        return ImageExtensions.Contains(extension);
    }

    private static string? GetDocumentUrl(string html)
    {
        var anchor = Regex.Match(html, @"<a\b(?<attributes>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (anchor.Success)
        {
            var href = GetAttributeValue(anchor.Groups["attributes"].Value, "href");
            if (href is not null)
            {
                return href;
            }
        }

        var image = Regex.Match(html, @"<img\b(?<attributes>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return image.Success ? GetAttributeValue(image.Groups["attributes"].Value, "src") : null;
    }

    private static string? GetAttributeValue(string attributes, string name)
    {
        var match = Regex.Match(attributes,
            $"(?:^|\\s){Regex.Escape(name)}\\s*=\\s*(?:\"(?<double>[^\"]*)\"|'(?<single>[^']*)'|(?<bare>[^\\s>]+))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return null;
        }

        var value = match.Groups["double"].Success ? match.Groups["double"].Value
            : match.Groups["single"].Success ? match.Groups["single"].Value
            : match.Groups["bare"].Value;
        return WebUtility.HtmlDecode(value);
    }

    private static string NormalizeFileName(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var name = Regex.Replace(Path.GetFileNameWithoutExtension(fileName), @"[^a-zA-Z0-9_-]+", "-").Trim('-', '_');
        if (string.IsNullOrWhiteSpace(name))
        {
            name = Guid.NewGuid().ToString("N");
        }

        return $"{name[..Math.Min(name.Length, 100)]}{extension}";
    }
}