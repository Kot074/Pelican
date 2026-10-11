using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Common;
using Pelican.Events.Models;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
public class SectionsController : ProxyControllerBase
{
    public SectionsController(
        IHttpClientFactory httpClientFactory,
        IProxyExceptionHandler exceptionHandler,
        ILogger<SectionsController> logger)
        : base(httpClientFactory, exceptionHandler, logger, "VectorMySQLProxy")
    {
    }

    // GET /api/sections
    [HttpGet]
    public async Task<IActionResult> GetAllSections()
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest("/api/sections");
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // GET /api/sections/{id}
    [HttpGet("{id}")]
    public async Task<IActionResult> GetSection(int id)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest($"/api/sections/{id}");
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // POST /api/sections
    [HttpPost]
    public async Task<IActionResult> CreateSection([FromBody] SectionCreateDto dto)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest("/api/sections", HttpMethod.Post, dto);
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // PUT /api/sections/{id}
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateSection(int id, [FromBody] SectionUpdateDto dto)
    {
        try
        {
            var request = CreateProxyRequest($"/api/sections/{id}", HttpMethod.Put, dto);
            var response = await CreateProxyClient().SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // DELETE /api/sections/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteSection(int id)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest($"/api/sections/{id}", HttpMethod.Delete);
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }
}
