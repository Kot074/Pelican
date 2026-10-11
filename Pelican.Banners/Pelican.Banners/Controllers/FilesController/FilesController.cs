using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pelican.Banners.DTOs;
using Pelican.Banners.Services.FTPVectorProxyService;
using Pelican.Banners.Services.FileNameService;
using Serilog;

namespace Pelican.Banners.Controllers.FilesController;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FilesController : ControllerBase
{
    private readonly IFTPVectorProxyService _ftpService;
    private readonly IFileNameService _fileNameService;
    private readonly Serilog.ILogger _logger;

    public FilesController(
        IFTPVectorProxyService ftpService,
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
            // 1. Валидация файла
            if (request.File == null || request.File.Length == 0)
            {
                _logger.Warning("[{CorrelationId}] Upload failed: file is empty or null", correlationId);
                return BadRequest(new { error = "File is required and cannot be empty", status = 400 });
            }
            
            // 2. Получение имени файла
            var fileName = request.FileName ?? request.File.FileName;
            _logger.Information("[{CorrelationId}] File upload requested: {FileName}, Size: {FileSize}", 
                correlationId, fileName, request.File.Length);
            
            // 3. Получение полного пути через FileNameService
            var remotePath = _fileNameService.GetRemotePath(request.File, fileName);
            _logger.Information("[{CorrelationId}] Normalized path: {RemotePath}", correlationId, remotePath);
            
            // 4. Загрузка через FTPVectorProxyService
            using var stream = request.File.OpenReadStream();
            var resultPath = await _ftpService.UploadFileAsync(stream, remotePath);
            
            _logger.Information("[{CorrelationId}] File uploaded successfully: {RemotePath}", correlationId, resultPath);
            
            return Ok(new FileUploadResponse(resultPath));
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "[{CorrelationId}] File upload failed: {FileName}", correlationId, request.File?.FileName);
            return StatusCode(500, new { error = "File upload failed", status = 500 });
        }
    }
}
