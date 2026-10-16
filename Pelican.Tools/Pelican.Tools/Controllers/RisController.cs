using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Pelican.Tools.Models;

namespace Pelican.Tools.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class RisController(IHttpClientFactory httpClientFactory, ILogger<RisController> logger) : ControllerBase
{
    private const int RisSectionId = 39;
    private const int RisCategoryId = 71;
    private const int MaximumFileSize = 25 * 1024 * 1024;
    private const string ProtocolsBasePath = "/images/pelican";

    private readonly HttpClient _mysqlClient = httpClientFactory.CreateClient("VectorMySQLProxy");
    private readonly HttpClient _ftpClient = httpClientFactory.CreateClient("VectorFTPProxy");

    [HttpGet("years")]
    public async Task<IActionResult> GetYears(CancellationToken cancellationToken)
    {
        var category = await GetRisCategoryAsync(cancellationToken);
        if (category.Result is not null)
        {
            return category.Result;
        }

        var content = new List<RisContentDto>();
        foreach (var state in new[] { 1, 0, -1 })
        {
            using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/content?catid={RisCategoryId}&state={state}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await MapProxyErrorAsync(response, cancellationToken);
            }

            content.AddRange(await response.Content.ReadFromJsonAsync<List<RisContentDto>>(cancellationToken: cancellationToken) ?? []);
        }

        var years = content
            .Where(item => item.Catid == RisCategoryId)
            .DistinctBy(item => item.Id)
            .Select(item => new RisYearDto(item.Id, item.Title))
            .OrderByDescending(item => item.Year, StringComparer.Ordinal)
            .ToList();

        return Ok(years);
    }

    [HttpPost("years")]
    public async Task<IActionResult> CreateYear([FromBody] CreateRisYearRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Year))
        {
            return BadRequest(new { error = "Year title is required" });
        }

        var category = await GetRisCategoryAsync(cancellationToken);
        if (category.Result is not null)
        {
            return category.Result;
        }

        using var duplicateCheck = await SendMysqlAsync(HttpMethod.Get, $"/api/content?catid={RisCategoryId}", cancellationToken);
        if (!duplicateCheck.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(duplicateCheck, cancellationToken);
        }

        var existingYears = await duplicateCheck.Content.ReadFromJsonAsync<List<RisContentDto>>(cancellationToken: cancellationToken) ?? [];
        if (existingYears.Any(item => string.Equals(item.Title, request.Year, StringComparison.Ordinal)))
        {
            return Conflict(new { error = "This RIS year already exists" });
        }

        using var response = await SendMysqlAsync(
            HttpMethod.Post,
            "/api/content",
            cancellationToken,
            new RisContentCreateDto(request.Year, string.Empty, RisCategoryId));
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        var created = await response.Content.ReadFromJsonAsync<RisContentDto>(cancellationToken: cancellationToken);
        if (created is null || created.Catid != RisCategoryId || created.Title != request.Year)
        {
            if (created is not null && created.Id > 0)
            {
                using var rollback = await SendMysqlAsync(HttpMethod.Delete, $"/api/content/{created.Id}", cancellationToken);
            }

            return StatusCode(StatusCodes.Status502BadGateway, new { error = "VectorMySQLProxy returned an invalid year record" });
        }

        return Created($"/api/Ris/years/{created.Id}/protocols", new RisYearDto(created.Id, created.Title));
    }

    [HttpDelete("years/{yearId:int}")]
    public async Task<IActionResult> DeleteYear(int yearId, CancellationToken cancellationToken)
    {
        var item = await GetYearContentAsync(yearId, cancellationToken);
        if (item.Result is not null)
        {
            return item.Result;
        }

        using var response = await SendMysqlAsync(HttpMethod.Delete, $"/api/content/{yearId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        return NoContent();
    }

    [HttpGet("years/{yearId:int}/protocols")]
    public async Task<IActionResult> GetProtocols(int yearId, CancellationToken cancellationToken)
    {
        var year = await GetYearContentAsync(yearId, cancellationToken);
        if (year.Result is not null)
        {
            return year.Result;
        }

        try
        {
            var protocols = ParseProtocols(year.Content!.IntroText);
            return Ok(protocols);
        }
        catch (FormatException exception)
        {
            logger.LogWarning(exception, "Invalid RIS HTML content for year record {YearId}", yearId);
            return BadRequest(new { error = "The year content contains invalid protocol HTML" });
        }
    }

    [HttpPost("years/{yearId:int}/protocols")]
    public async Task<IActionResult> ReplaceProtocols(
        int yearId,
        [FromBody] List<RisProtocolRequest>? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(new { error = "A protocols array is required" });
        }

        var normalizedProtocols = new List<(string Id, string Title, string Url)>();
        foreach (var protocol in request)
        {
            if (protocol is null || string.IsNullOrWhiteSpace(protocol.Title) || protocol.Title.Length > 500 ||
                string.IsNullOrWhiteSpace(protocol.Url))
            {
                return BadRequest(new { error = "Each protocol requires a title (maximum 500 characters) and a non-empty URL/path" });
            }

            normalizedProtocols.Add((Guid.NewGuid().ToString("N"), protocol.Title.Trim(), protocol.Url));
        }

        var year = await GetYearContentAsync(yearId, cancellationToken);
        if (year.Result is not null)
        {
            return year.Result;
        }

        string updatedHtml;
        try
        {
            updatedHtml = ReplaceAllProtocols(year.Content!.IntroText, normalizedProtocols);
        }
        catch (FormatException)
        {
            return BadRequest(new { error = "The year content contains invalid protocol HTML" });
        }

        var saveResult = await SaveYearHtmlAsync(year.Content!, updatedHtml, cancellationToken);
        if (saveResult is not null)
        {
            return saveResult;
        }

        return Ok(normalizedProtocols.Select(protocol =>
            new RisProtocolDto(protocol.Id, protocol.Title, protocol.Url)).ToList());
    }

    [HttpPut("years/{yearId:int}/protocols/{protocolId}")]
    public Task<IActionResult> UpdateProtocol(int yearId, string protocolId, [FromBody] RisProtocolRequest request, CancellationToken cancellationToken) =>
        MutateProtocolAsync(yearId, protocolId, request, cancellationToken);

    [HttpDelete("years/{yearId:int}/protocols/{protocolId}")]
    public async Task<IActionResult> DeleteProtocol(int yearId, string protocolId, CancellationToken cancellationToken)
    {
        var year = await GetYearContentAsync(yearId, cancellationToken);
        if (year.Result is not null)
        {
            return year.Result;
        }

        List<ParsedProtocol> protocols;
        try
        {
            protocols = ParseProtocolNodes(year.Content!.IntroText);
        }
        catch (FormatException)
        {
            return BadRequest(new { error = "The year content contains invalid protocol HTML" });
        }

        var matches = protocols.Where(item => item.Id == protocolId).ToList();
        if (matches.Count == 0)
        {
            return NotFound(new { error = "Protocol was not found" });
        }

        if (matches.Count != 1)
        {
            return Conflict(new { error = "Protocol identifier is ambiguous; update the legacy HTML before retrying" });
        }

        var updatedHtml = RemoveProtocol(year.Content!.IntroText, matches[0]);
        var saveResult = await SaveYearHtmlAsync(year.Content!, updatedHtml, cancellationToken);
        return saveResult ?? NoContent();
    }

    [HttpPost("protocol-file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumFileSize)]
    public async Task<IActionResult> UploadProtocolFile(
        [FromForm] IFormFile? file,
        [FromForm] string? year,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(year))
        {
            return BadRequest(new { error = "Year title is required" });
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "A non-empty protocol file is required" });
        }

        if (file.Length > MaximumFileSize)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = "Protocol file exceeds the 25 MB limit" });
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "Only PDF protocol files are supported" });
        }

        var safeFileName = NormalizeFileName(Path.GetFileName(file.FileName));
        var relativePath = $"{ProtocolsBasePath}/ris-{year}/{safeFileName}";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/files?path={Uri.EscapeDataString(relativePath)}")
        {
            Content = new StreamContent(file.OpenReadStream())
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        AddAuthorization(request);

        using var response = await _ftpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        return Ok(new RisProtocolUploadResponse(relativePath));
    }

    private async Task<IActionResult> MutateProtocolAsync(
        int yearId,
        string? protocolId,
        RisProtocolRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 500 ||
            string.IsNullOrWhiteSpace(request.Url))
        {
            return BadRequest(new { error = "A title (maximum 500 characters) and a non-empty URL/path are required" });
        }

        var year = await GetYearContentAsync(yearId, cancellationToken);
        if (year.Result is not null)
        {
            return year.Result;
        }

        List<ParsedProtocol> protocols;
        try
        {
            protocols = ParseProtocolNodes(year.Content!.IntroText);
        }
        catch (FormatException)
        {
            return BadRequest(new { error = "The year content contains invalid protocol HTML" });
        }

        var newProtocolId = protocolId is null || protocolId.StartsWith("legacy-", StringComparison.Ordinal)
            ? Guid.NewGuid().ToString("N")
            : protocolId;
        var element = BuildProtocolElement(request.Title.Trim(), request.Url, newProtocolId);
        string updatedHtml;
        if (protocolId is null)
        {
            updatedHtml = string.IsNullOrWhiteSpace(year.Content!.IntroText)
                ? element
                : $"{year.Content.IntroText}<br />{element}";
        }
        else
        {
            var matches = protocols.Where(item => item.Id == protocolId).ToList();
            if (matches.Count == 0)
            {
                return NotFound(new { error = "Protocol was not found" });
            }

            if (matches.Count != 1)
            {
                return Conflict(new { error = "Protocol identifier is ambiguous; update the legacy HTML before retrying" });
            }

            updatedHtml = ReplaceProtocol(year.Content!.IntroText, matches[0], element);
        }

        var saveResult = await SaveYearHtmlAsync(year.Content!, updatedHtml, cancellationToken);
        if (saveResult is not null)
        {
            return saveResult;
        }

        var saved = new RisProtocolDto(newProtocolId, request.Title.Trim(), request.Url);
        return protocolId is null
            ? Created($"/api/Ris/years/{yearId}/protocols/{newProtocolId}", saved)
            : Ok(saved);
    }

    private async Task<(RisContentDto? Content, IActionResult? Result)> GetYearContentAsync(int yearId, CancellationToken cancellationToken)
    {
        using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/content/{yearId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return (null, NotFound(new { error = "RIS year was not found" }));
        }

        if (!response.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(response, cancellationToken));
        }

        var content = await response.Content.ReadFromJsonAsync<RisContentDto>(cancellationToken: cancellationToken);
        if (content is null || content.Catid != RisCategoryId)
        {
            return (null, NotFound(new { error = "RIS year was not found" }));
        }

        return (content, null);
    }

    private async Task<(RisCategoryResponse? Category, IActionResult? Result)> GetRisCategoryAsync(CancellationToken cancellationToken)
    {
        using var sectionsResponse = await SendMysqlAsync(HttpMethod.Get, "/api/sections", cancellationToken);
        if (!sectionsResponse.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(sectionsResponse, cancellationToken));
        }

        var sections = await sectionsResponse.Content.ReadFromJsonAsync<List<RisSectionResponse>>(cancellationToken: cancellationToken) ?? [];
        var section = sections.SingleOrDefault(item => item.Id == RisSectionId);
        if (section is null)
        {
            return (null, Conflict(new { error = "Configured RIS section was not found" }));
        }

        using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/categories/{RisCategoryId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return (null, NotFound(new { error = "RIS category was not found" }));
        }

        if (!response.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(response, cancellationToken));
        }

        var category = await response.Content.ReadFromJsonAsync<RisCategoryResponse>(cancellationToken: cancellationToken);
        if (category is null ||
            (!string.Equals(category.Section, RisSectionId.ToString(), StringComparison.Ordinal) &&
             !string.Equals(category.Section, section.Title, StringComparison.OrdinalIgnoreCase)))
        {
            return (null, Conflict(new { error = "RIS category is not assigned to the configured section" }));
        }

        return (category, null);
    }

    private async Task<IActionResult?> SaveYearHtmlAsync(RisContentDto year, string html, CancellationToken cancellationToken)
    {
        using var response = await SendMysqlAsync(
            HttpMethod.Put,
            $"/api/content/{year.Id}",
            cancellationToken,
            new RisContentUpdateDto(IntroText: html));

        if (response.IsSuccessStatusCode)
        {
            return null;
        }

        return await MapProxyErrorAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendMysqlAsync(
        HttpMethod method,
        string endpoint,
        CancellationToken cancellationToken,
        object? body = null)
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
        var details = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogWarning("VectorMySQLProxy request failed with HTTP {StatusCode}", (int)response.StatusCode);
        return StatusCode((int)response.StatusCode, new { error = string.IsNullOrWhiteSpace(details) ? "Upstream service request failed" : details });
    }

    private static string NormalizeFileName(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var name = Path.GetFileNameWithoutExtension(fileName);
        var normalized = Regex.Replace(name, @"[^a-zA-Z0-9_-]+", "-").Trim('-', '_');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            normalized = Guid.NewGuid().ToString("N");
        }

        return $"{normalized[..Math.Min(normalized.Length, 100)]}{extension}";
    }

    private static List<RisProtocolDto> ParseProtocols(string html) => ParseProtocolNodes(html).Select(ToDto).ToList();

    private static List<ParsedProtocol> ParseProtocolNodes(string html)
    {
        var result = new List<ParsedProtocol>();
        foreach (Match match in Regex.Matches(html, @"<a\b(?<attrs>[^>]*)>(?<body>[\s\S]*?)</a\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            var href = GetAttribute(match.Groups["attrs"].Value, "href");
            if (string.IsNullOrWhiteSpace(href))
            {
                continue;
            }

            var body = match.Groups["body"].Value;
            var title = ExtractInnerText(body);
            var id = GetAttribute(match.Groups["attrs"].Value, "data-ris-id") ?? LegacyId(match.Value);
            result.Add(new ParsedProtocol(id, href, title, match.Index, match.Length));
        }

        return result;
    }

    private static string? GetAttribute(string attributes, string name)
    {
        var match = Regex.Match(attributes, $"(?:^|\\s){Regex.Escape(name)}\\s*=\\s*(?:\"(?<double>[^\"]*)\"|'(?<single>[^']*)'|(?<bare>[^\\s>]+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return null;
        }

        var value = match.Groups["double"].Success ? match.Groups["double"].Value
            : match.Groups["single"].Success ? match.Groups["single"].Value
            : match.Groups["bare"].Value;
        return WebUtility.HtmlDecode(value);
    }

    private static string LegacyId(string html)
    {
        return $"legacy-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(html))).ToLowerInvariant()}";
    }

    private static string ExtractInnerText(string html)
    {
        var text = Regex.Replace(html, @"<(script|style)\b[^>]*>[\s\S]*?</\1\s*>", string.Empty, RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<\s*br\s*/?\s*>|</\s*(p|div|li|tr|h[1-6])\s*>", " ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]*>", string.Empty);
        return Regex.Replace(WebUtility.HtmlDecode(text), @"\s+", " ").Trim();
    }

    private static string BuildProtocolElement(string title, string url, string id) =>
        $"<p><a href=\"{WebUtility.HtmlEncode(url)}\" target=\"_blank\" data-ris-id=\"{id}\">{WebUtility.HtmlEncode(title)}<span style=\"line-height: 1.3em;\"><img src=\"/images/dw.jpg\" border=\"0\" alt=\"Скачать\" /></span></a></p>";

    private static string ReplaceAllProtocols(string html, IReadOnlyList<(string Id, string Title, string Url)> protocols)
    {
        var existingProtocols = ParseProtocolNodes(html);
        var preservedContent = new StringBuilder(html.Length);
        var sourceOffset = 0;
        foreach (var protocol in existingProtocols)
        {
            preservedContent.Append(html, sourceOffset, protocol.Index - sourceOffset);
            sourceOffset = protocol.Index + protocol.Length;
        }
        preservedContent.Append(html, sourceOffset, html.Length - sourceOffset);

        var protocolHtml = string.Join("", protocols.Select(protocol =>
            BuildProtocolElement(protocol.Title, protocol.Url, protocol.Id)));
        if (string.IsNullOrEmpty(protocolHtml))
        {
            return preservedContent.ToString();
        }

        return string.IsNullOrWhiteSpace(preservedContent.ToString())
            ? protocolHtml
            : $"{preservedContent}{protocolHtml}";
    }

    private static string ReplaceProtocol(string html, ParsedProtocol protocol, string replacement) =>
        html[..protocol.Index] + replacement + html[(protocol.Index + protocol.Length)..];

    private static string RemoveProtocol(string html, ParsedProtocol protocol) =>
        html[..protocol.Index] + html[(protocol.Index + protocol.Length)..];

    private static RisProtocolDto ToDto(ParsedProtocol protocol) => new(protocol.Id, protocol.Title, protocol.Url);

    private sealed record ParsedProtocol(string Id, string Url, string Title, int Index, int Length);
}

public sealed record CreateRisYearRequest(string Year);

public sealed record RisCategoryResponse(int Id, string Section, string Title);

public sealed record RisSectionResponse(int Id, string Title);