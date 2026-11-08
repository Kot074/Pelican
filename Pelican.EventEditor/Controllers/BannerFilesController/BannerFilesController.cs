using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.ProxyService;
using Pelican.Banners.Services.FileNameService;
using Serilog;

namespace Pelican.Banners.Controllers.FilesController;

[ApiController]
[Route("api/banner-files")]
[Authorize]
public class FilesController : ControllerBase
{
    private readonly IProxyFileService _ftpService;
    private readonly IFileNameService _fileNameService;
    private readonly Serilog.ILogger _logger;

    public FilesController(
        IProxyFileService ftpService,
        IFileNameService fileNameService,
        Serilog.ILogger logger)
    {
        _ftpService = ftpService;
        _fileNameService = fileNameService;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<FileUploadResponse>> UploadFile([FromForm] FileUploadRequest request)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        
        try
        {
            // 1. Р’Р°Р»РёРґР°С†РёСЏ С„Р°Р№Р»Р°
            if (request.File == null || request.File.Length == 0)
            {
                _logger.Warning("[{CorrelationId}] Upload failed: file is empty or null", correlationId);
                return BadRequest(new { error = "File is required and cannot be empty", status = 400 });
            }
            
            // 2. РџРѕР»СѓС‡РµРЅРёРµ РёРјРµРЅРё С„Р°Р№Р»Р°
            var fileName = request.FileName ?? request.File.FileName;
            _logger.Information("[{CorrelationId}] File upload requested; size {FileSize} bytes",
                correlationId, request.File.Length);
            
            // 3. РџРѕР»СѓС‡РµРЅРёРµ РїРѕР»РЅРѕРіРѕ РїСѓС‚Рё С‡РµСЂРµР· FileNameService
            var remotePath = _fileNameService.GetRemotePath(request.File, fileName);
            _logger.Information("[{CorrelationId}] File upload destination resolved", correlationId);
            
            // 4. Р—Р°РіСЂСѓР·РєР° С‡РµСЂРµР· Pelican.Proxy
            using var stream = request.File.OpenReadStream();
            var resultPath = await _ftpService.UploadFileAsync(stream, remotePath);
            
            _logger.Information("[{CorrelationId}] File uploaded successfully", correlationId);
            
            return Ok(new FileUploadResponse(resultPath));
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var errorCategory = ex is OperationCanceledException ? "Timeout" : ex is HttpRequestException ? "HttpRequest" : "Unexpected";
            _logger.Error("[{CorrelationId}] File upload failed; error category {ErrorCategory} and type {ErrorType}",
                correlationId,
                errorCategory,
                ex.GetType().Name);
            return StatusCode(500, new { error = "File upload failed", status = 500 });
        }
    }
}
