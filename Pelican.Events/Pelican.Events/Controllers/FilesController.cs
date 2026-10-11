using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Common;
using Pelican.Events.Models;
using Pelican.Events.Services;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
public class FilesController : ControllerBase
{
    private readonly IFtpUploadService _ftpUploadService;
    private readonly ILogger<FilesController> _logger;
    private readonly IProxyExceptionHandler _exceptionHandler;

    public FilesController(IFtpUploadService ftpUploadService, ILogger<FilesController> logger, IProxyExceptionHandler exceptionHandler)
    {
        _ftpUploadService = ftpUploadService;
        _logger = logger;
        _exceptionHandler = exceptionHandler;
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
            await Request.Body.CopyToAsync(ms);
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
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException("VectorFTPProxy", ex);
            return StatusCode(statusCode, message);
        }
    }
}
