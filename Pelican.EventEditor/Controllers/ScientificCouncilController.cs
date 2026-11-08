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
public sealed class ScientificCouncilController(IHttpClientFactory httpClientFactory, ILogger<ScientificCouncilController> logger) : ControllerBase
{
    private const int ScientificCouncilSectionId = 159;
    private const int ScientificCouncilCategoryId = 200;
    private const int MaximumFileSize = 25 * 1024 * 1024;
    private const string ProtocolsBasePath = "/images/pelican";

    private readonly HttpClient _mysqlClient = httpClientFactory.CreateClient("ProxyService");
    private readonly HttpClient _ftpClient = httpClientFactory.CreateClient("ProxyService");

    [HttpGet("years")]
    public async Task<IActionResult> GetYears(CancellationToken cancellationToken)
    {
        var category = await GetScientificCouncilCategoryAsync(cancellationToken);
        if (category.Result is not null)
        {
            return category.Result;
        }

        var content = new List<ScientificCouncilContentDto>();
        foreach (var state in new[] { 1, 0, -1 })
        {
            using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/content?catid={ScientificCouncilCategoryId}&state={state}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await MapProxyErrorAsync(response, cancellationToken);
            }

            content.AddRange(await response.Content.ReadFromJsonAsync<List<ScientificCouncilContentDto>>(cancellationToken: cancellationToken) ?? []);
        }

        var years = content
            .Where(item => item.Catid == ScientificCouncilCategoryId)
            .DistinctBy(item => item.Id)
            .Select(item => new ScientificCouncilYearDto(item.Id, item.Title))
            .OrderByDescending(item => item.Year, StringComparer.Ordinal)
            .ToList();

        return Ok(years);
    }

    [HttpPost("years")]
    public async Task<IActionResult> CreateYear([FromBody] CreateScientificCouncilYearRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Year))
        {
            return BadRequest(new { error = "Необходимо указать год" });
        }

        var category = await GetScientificCouncilCategoryAsync(cancellationToken);
        if (category.Result is not null)
        {
            return category.Result;
        }

        using var duplicateCheck = await SendMysqlAsync(HttpMethod.Get, $"/api/content?catid={ScientificCouncilCategoryId}", cancellationToken);
        if (!duplicateCheck.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(duplicateCheck, cancellationToken);
        }

        var existingYears = await duplicateCheck.Content.ReadFromJsonAsync<List<ScientificCouncilContentDto>>(cancellationToken: cancellationToken) ?? [];
        if (existingYears.Any(item => string.Equals(item.Title, request.Year, StringComparison.Ordinal)))
        {
            return Conflict(new { error = "Год Научного совета уже существует" });
        }

        using var response = await SendMysqlAsync(
            HttpMethod.Post,
            "/api/content",
            cancellationToken,
            new ScientificCouncilContentCreateDto(request.Year, string.Empty, ScientificCouncilCategoryId));
        if (!response.IsSuccessStatusCode)
        {
            return await MapProxyErrorAsync(response, cancellationToken);
        }

        var created = await response.Content.ReadFromJsonAsync<ScientificCouncilContentDto>(cancellationToken: cancellationToken);
        if (created is null || created.Catid != ScientificCouncilCategoryId || created.Title != request.Year)
        {
            if (created is not null && created.Id > 0)
            {
                using var rollback = await SendMysqlAsync(HttpMethod.Delete, $"/api/content/{created.Id}", cancellationToken);
            }

            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Pelican.Proxy returned an invalid year record" });
        }

        return Created($"/api/ScientificCouncil/years/{created.Id}/protocols", new ScientificCouncilYearDto(created.Id, created.Title));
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
            logger.LogWarning("Invalid Научный совет HTML content for year record {YearId}; error type {ErrorType}", yearId, exception.GetType().Name);
            return BadRequest(new { error = "Содержимое года содержит некорректную HTML-разметку протоколов" });
        }
    }

    [HttpPost("years/{yearId:int}/protocols")]
    public async Task<IActionResult> ReplaceProtocols(
        int yearId,
        [FromBody] List<ScientificCouncilProtocolRequest>? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(new { error = "Необходимо передать список протоколов" });
        }

        var normalizedProtocols = new List<(string Id, string Title, string Url)>();
        foreach (var protocol in request)
        {
            if (protocol is null || string.IsNullOrWhiteSpace(protocol.Title) || protocol.Title.Length > 500 ||
                string.IsNullOrWhiteSpace(protocol.Url))
            {
                return BadRequest(new { error = "Для каждого протокола необходимо указать название (не более 500 символов) и ссылку или путь к файлу" });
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
            return BadRequest(new { error = "Содержимое года содержит некорректную HTML-разметку протоколов" });
        }

        var saveResult = await SaveYearHtmlAsync(year.Content!, updatedHtml, cancellationToken);
        if (saveResult is not null)
        {
            return saveResult;
        }

        return Ok(normalizedProtocols.Select(protocol =>
            new ScientificCouncilProtocolDto(protocol.Id, protocol.Title, protocol.Url)).ToList());
    }

    [HttpPut("years/{yearId:int}/protocols/{protocolId}")]
    public Task<IActionResult> UpdateProtocol(int yearId, string protocolId, [FromBody] ScientificCouncilProtocolRequest request, CancellationToken cancellationToken) =>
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
            return BadRequest(new { error = "Содержимое года содержит некорректную HTML-разметку протоколов" });
        }

        var matches = protocols.Where(item => item.Id == protocolId).ToList();
        if (matches.Count == 0)
        {
            return NotFound(new { error = "Протокол не найден" });
        }

        if (matches.Count != 1)
        {
            return Conflict(new { error = "Идентификатор протокола неоднозначен; обновите существующую HTML-разметку" });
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
            return BadRequest(new { error = "Необходимо указать год" });
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "Необходимо передать непустой файл протокола" });
        }

        if (file.Length > MaximumFileSize)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = "Размер файла протокола превышает 25 МБ" });
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "Поддерживаются только PDF-файлы протоколов" });
        }

        var safeFileName = NormalizeFileName(Path.GetFileName(file.FileName));
        var relativePath = $"{ProtocolsBasePath}/scientific-council-{year}/{safeFileName}";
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

        return Ok(new ScientificCouncilProtocolUploadResponse(relativePath));
    }

    private async Task<IActionResult> MutateProtocolAsync(
        int yearId,
        string? protocolId,
        ScientificCouncilProtocolRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 500 ||
            string.IsNullOrWhiteSpace(request.Url))
        {
            return BadRequest(new { error = "Необходимо указать название (не более 500 символов) и ссылку или путь к файлу" });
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
            return BadRequest(new { error = "Содержимое года содержит некорректную HTML-разметку протоколов" });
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
                return NotFound(new { error = "Протокол не найден" });
            }

            if (matches.Count != 1)
            {
                return Conflict(new { error = "Идентификатор протокола неоднозначен; обновите существующую HTML-разметку" });
            }

            updatedHtml = ReplaceProtocol(year.Content!.IntroText, matches[0], element);
        }

        var saveResult = await SaveYearHtmlAsync(year.Content!, updatedHtml, cancellationToken);
        if (saveResult is not null)
        {
            return saveResult;
        }

        var saved = new ScientificCouncilProtocolDto(newProtocolId, request.Title.Trim(), request.Url);
        return protocolId is null
            ? Created($"/api/ScientificCouncil/years/{yearId}/protocols/{newProtocolId}", saved)
            : Ok(saved);
    }

    private async Task<(ScientificCouncilContentDto? Content, IActionResult? Result)> GetYearContentAsync(int yearId, CancellationToken cancellationToken)
    {
        using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/content/{yearId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return (null, NotFound(new { error = "Запись года Научного совета не найдена" }));
        }

        if (!response.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(response, cancellationToken));
        }

        var content = await response.Content.ReadFromJsonAsync<ScientificCouncilContentDto>(cancellationToken: cancellationToken);
        if (content is null || content.Catid != ScientificCouncilCategoryId)
        {
            return (null, NotFound(new { error = "Запись года Научного совета не найдена" }));
        }

        var validation = await ValidateScientificCouncilCategoryAsync(cancellationToken);
        if (validation.Result is not null)
        {
            return (null, validation.Result);
        }

        return (content, null);
    }

    private async Task<(ScientificCouncilCategoryResponse? Category, IActionResult? Result)> GetScientificCouncilCategoryAsync(CancellationToken cancellationToken)
    {
        var validation = await ValidateScientificCouncilCategoryAsync(cancellationToken);
        return validation.Result is not null
            ? (null, validation.Result)
            : (validation.Category, null);
    }

    private async Task<(ScientificCouncilCategoryResponse? Category, IActionResult? Result)> ValidateScientificCouncilCategoryAsync(CancellationToken cancellationToken)
    {
        using var sectionsResponse = await SendMysqlAsync(HttpMethod.Get, "/api/sections", cancellationToken);
        if (!sectionsResponse.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(sectionsResponse, cancellationToken));
        }

        var sections = await sectionsResponse.Content.ReadFromJsonAsync<List<ScientificCouncilSectionResponse>>(cancellationToken: cancellationToken) ?? [];
        var section = sections.SingleOrDefault(item => item.Id == ScientificCouncilSectionId);
        if (section is null)
        {
            return (null, Conflict(new { error = "Раздел Научного совета не найден" }));
        }

        using var response = await SendMysqlAsync(HttpMethod.Get, $"/api/categories/{ScientificCouncilCategoryId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return (null, NotFound(new { error = "Категория Научного совета не найдена" }));
        }

        if (!response.IsSuccessStatusCode)
        {
            return (null, await MapProxyErrorAsync(response, cancellationToken));
        }

        var category = await response.Content.ReadFromJsonAsync<ScientificCouncilCategoryResponse>(cancellationToken: cancellationToken);
        if (category is null ||
            (!string.Equals(category.Section, ScientificCouncilSectionId.ToString(), StringComparison.Ordinal) &&
             !string.Equals(category.Section, section.Title, StringComparison.OrdinalIgnoreCase)))
        {
            return (null, Conflict(new { error = "Категория Научного совета не относится к настроенному разделу" }));
        }

        return (category, null);
    }

    private async Task<IActionResult?> SaveYearHtmlAsync(ScientificCouncilContentDto year, string html, CancellationToken cancellationToken)
    {
        using var response = await SendMysqlAsync(
            HttpMethod.Put,
            $"/api/content/{year.Id}",
            cancellationToken,
            new ScientificCouncilContentUpdateDto(IntroText: html));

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
        logger.LogWarning("Pelican.Proxy scientific council request failed with HTTP {StatusCode} TraceId={TraceId}",
            (int)response.StatusCode, System.Diagnostics.Activity.Current?.TraceId.ToString());
        return StatusCode((int)response.StatusCode, new { error = "Upstream service request failed" });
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

    private static List<ScientificCouncilProtocolDto> ParseProtocols(string html) => ParseProtocolNodes(html).Select(ToDto).ToList();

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
            var id = GetAttribute(match.Groups["attrs"].Value, "data-scientific-council-id") ?? LegacyId(match.Value);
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
        $"<p><a href=\"{WebUtility.HtmlEncode(url)}\" target=\"_blank\" data-scientific-council-id=\"{id}\">{WebUtility.HtmlEncode(title)}<span style=\"line-height: 1.3em;\"><img src=\"/images/dw.jpg\" border=\"0\" alt=\"Скачать\" /></span></a></p>";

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

    private static ScientificCouncilProtocolDto ToDto(ParsedProtocol protocol) => new(protocol.Id, protocol.Title, protocol.Url);

    private sealed record ParsedProtocol(string Id, string Url, string Title, int Index, int Length);
}

public sealed record CreateScientificCouncilYearRequest(string Year);

public sealed record ScientificCouncilCategoryResponse(int Id, string Section, string Title);

public sealed record ScientificCouncilSectionResponse(int Id, string Title);