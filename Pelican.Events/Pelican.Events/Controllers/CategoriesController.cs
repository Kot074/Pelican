using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Common;
using Pelican.Events.Models;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
public class CategoriesController : ProxyControllerBase
{
    public CategoriesController(
        IHttpClientFactory httpClientFactory,
        IProxyExceptionHandler exceptionHandler,
        ILogger<CategoriesController> logger)
        : base(httpClientFactory, exceptionHandler, logger, "VectorMySQLProxy")
    {
    }

    // GET /api/categories
    [HttpGet]
    public async Task<IActionResult> GetAllCategories([FromQuery] int? sectionId)
    {
        try
        {
            var client = CreateProxyClient();
            var request = sectionId.HasValue
                ? CreateProxyRequest($"/api/categories?section={sectionId.Value}")
                : CreateProxyRequest("/api/categories");

            var response = await client.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var categories = await response.Content.ReadFromJsonAsync<List<CategoryDto>>() ?? new();
                return Ok(categories);
            }
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // GET /api/categories/{categoryId}
    [HttpGet("{categoryId}")]
    public async Task<IActionResult> GetCategory(int categoryId)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest($"/api/categories/{categoryId}");
            var response = await client.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var category = await response.Content.ReadFromJsonAsync<CategoryDto>();
                if (category != null)
                    return Ok(category);
                return NotFound();
            }
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // POST /api/categories
    [HttpPost]
    public async Task<IActionResult> CreateCategory([FromBody] CategoryCreateDto dto)
    {
        try
        {
            var proxyDto = new CategoryCreateProxyDto
            {
                Title = dto.Title,
                Section = dto.SectionId.ToString()
            };

            var client = CreateProxyClient();
            var request = CreateProxyRequest("/api/categories", HttpMethod.Post, proxyDto);
            var response = await client.SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // PUT /api/categories/{categoryId}
    [HttpPut("{categoryId}")]
    public async Task<IActionResult> UpdateCategory(int categoryId, [FromBody] CategoryUpdateDto dto)
    {
        try
        {
            var request = CreateProxyRequest($"/api/categories/{categoryId}", HttpMethod.Put, dto);
            var response = await CreateProxyClient().SendAsync(request);
            return await MapResponseAsync(response);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = _exceptionHandler.HandleException(_proxyServiceName, ex);
            return StatusCode(statusCode, message);
        }
    }

    // DELETE /api/categories/{categoryId}
    [HttpDelete("{categoryId}")]
    public async Task<IActionResult> DeleteCategory(int categoryId)
    {
        try
        {
            var client = CreateProxyClient();
            var request = CreateProxyRequest($"/api/categories/{categoryId}", HttpMethod.Delete);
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
