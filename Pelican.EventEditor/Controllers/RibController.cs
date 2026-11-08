using Microsoft.AspNetCore.Mvc;

namespace Pelican.Tools.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RibController : ControllerBase
{
    private const string RibPath = "/images/rib.pdf";
    private const string RibOldPath = "/images/rib_old.pdf";
    private readonly HttpClient _ftpClient;
    private readonly ILogger<RibController> _logger;

    public RibController(IHttpClientFactory httpClientFactory, ILogger<RibController> logger)
    {
        _ftpClient = httpClientFactory.CreateClient("ProxyService");
        _logger = logger;
    }

    [HttpGet("rib_old")]
    public IActionResult RibOld()
    {
        return Ok(new
        {
            name = "RIB",
            path = RibOldPath
        });
    }

    [HttpPost("rib")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Rib([FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "PDF file is required and cannot be empty" });
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "Only PDF files are allowed" });
        }

        var backupResult = await BackupCurrentRibAsync(cancellationToken);
        if (!backupResult.Success)
        {
            _logger.LogWarning("Pelican.Proxy RIB backup stage failed; TraceId={TraceId}",
                System.Diagnostics.Activity.Current?.TraceId.ToString());
            return StatusCode(StatusCodes.Status502BadGateway, new { error = backupResult.Error });
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/files?path={Uri.EscapeDataString(RibPath)}");
        request.Content = new StreamContent(file.OpenReadStream());

        if (Request.Headers.TryGetValue("Authorization", out var authorization))
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization.ToString());
        }

        using var response = await _ftpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Pelican.Proxy RIB upload failed with HTTP {StatusCode} TraceId={TraceId}",
                (int)response.StatusCode, System.Diagnostics.Activity.Current?.TraceId.ToString());
            return StatusCode((int)response.StatusCode, new { error = "Failed to upload RIB file" });
        }

        _logger.LogInformation("RIB PDF uploaded successfully; FileSize={FileSize}", file.Length);
        return Ok(new { path = RibPath });
    }

    private async Task<(bool Success, string? Error)> BackupCurrentRibAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var downloadRequest = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/files/download?path={Uri.EscapeDataString(RibPath)}");
            AddAuthorizationHeader(downloadRequest);

            using var downloadResponse = await _ftpClient.SendAsync(
                downloadRequest,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (downloadResponse.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return (true, null);
            }

            if (!downloadResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("Pelican.Proxy RIB backup download failed with HTTP {StatusCode} TraceId={TraceId}",
                    (int)downloadResponse.StatusCode, System.Diagnostics.Activity.Current?.TraceId.ToString());
                return (false, await GetFtpErrorAsync(downloadResponse, cancellationToken));
            }

            await using var previousRibStream = await downloadResponse.Content.ReadAsStreamAsync(cancellationToken);
            using var backupRequest = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/files?path={Uri.EscapeDataString(RibOldPath)}")
            {
                Content = new StreamContent(previousRibStream)
            };
            AddAuthorizationHeader(backupRequest);

            using var backupResponse = await _ftpClient.SendAsync(backupRequest, cancellationToken);
            if (!backupResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("Pelican.Proxy RIB backup upload failed with HTTP {StatusCode} TraceId={TraceId}",
                    (int)backupResponse.StatusCode, System.Diagnostics.Activity.Current?.TraceId.ToString());
                return (false, await GetFtpErrorAsync(backupResponse, cancellationToken));
            }

            return (true, null);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError("Pelican.Proxy RIB backup failed with category HttpRequest, type {ErrorType}, TraceId={TraceId}",
                exception.GetType().Name, System.Diagnostics.Activity.Current?.TraceId.ToString());
            return (false, "Failed to back up the current RIB file");
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError("Pelican.Proxy RIB backup failed with category Timeout, type {ErrorType}, TraceId={TraceId}",
                exception.GetType().Name, System.Diagnostics.Activity.Current?.TraceId.ToString());
            return (false, "Failed to back up the current RIB file");
        }
    }

    private void AddAuthorizationHeader(HttpRequestMessage request)
    {
        if (Request.Headers.TryGetValue("Authorization", out var authorization))
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization.ToString());
        }
    }

    private static async Task<string> GetFtpErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        return "Failed to save the previous RIB file";
    }
}