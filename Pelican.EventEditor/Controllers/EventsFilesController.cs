using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Common;
using Pelican.Events.Models;
using Pelican.Events.Services;

namespace Pelican.Events.Controllers;

[Route("api/events-files")]
[ApiController]
public class FilesController : ControllerBase
{
    private readonly IFtpUploadService _ftpUploadService;
    private readonly ILogger<FilesController> _logger;
    public FilesController(IFtpUploadService ftpUploadService, ILogger<FilesController> logger)
    {
        _ftpUploadService = ftpUploadService;
        _logger = logger;
    }

    // POST /api/files/upload
    [HttpPost("upload")]
    public async Task<IActionResult> UploadFile([FromQuery] string fileName)
    {
        try
        {
            if (string.IsNullOrEmpty(fileName))
                return BadRequest("File name is required (provide fileName query parameter)");

            using var ms = new MemoryStream();
            await Request.Body.CopyToAsync(ms, HttpContext.RequestAborted);
            var fileBytes = ms.ToArray();

            if (fileBytes.Length == 0)
                return BadRequest("File is empty");

            var filePath = await _ftpUploadService.UploadFileAsync(fileBytes, fileName, DateTime.UtcNow);

            return Ok(new FileUploadResponse
            {
                FilePath = filePath,
                FileName = Path.GetFileName(filePath)
            });
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var errorCategory = ex is OperationCanceledException ? "Timeout" : ex is HttpRequestException ? "HttpRequest" : "Unexpected";
            _logger.LogError("FTP upload request failed; error category {ErrorCategory} and type {ErrorType} TraceId={TraceId}",
                errorCategory,
                ex.GetType().Name,
                System.Diagnostics.Activity.Current?.TraceId.ToString());

            if (ex is HttpRequestException { StatusCode: { } downstreamStatus })
            {
                return StatusCode((int)downstreamStatus, new { error = "FTP upload request failed" });
            }

            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "FTP upload request failed" });
        }
    }
}
