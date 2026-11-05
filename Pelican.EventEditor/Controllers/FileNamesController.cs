using Microsoft.AspNetCore.Mvc;
using Pelican.Events.Models;
using Pelican.Events.Services.FileNameService;

namespace Pelican.Events.Controllers;

[Route("api/file-names")]
[ApiController]
public class FileNamesController : ControllerBase
{
    private readonly IFileNameRepository _repository;
    private readonly ILogger<FileNamesController> _logger;

    public FileNamesController(IFileNameRepository repository, ILogger<FileNamesController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    // GET /api/file-names
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var names = (await _repository.GetAllAsync(HttpContext.RequestAborted))
            .OrderBy(name => name.Name);
        return Ok(names);
    }

    // GET /api/file-names/{id}
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var name = await _repository.GetByIdAsync(id, HttpContext.RequestAborted);
        if (name == null) return NotFound();
        return Ok(name);
    }

    // POST /api/file-names
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] FileNameCreateDto dto)
    {
        var name = await _repository.CreateAsync(dto.Name, HttpContext.RequestAborted);
        _logger.LogInformation("File name created: {Id} - {Name}", name.Id, name.Name);
        return CreatedAtAction(nameof(GetById), new { id = name.Id }, name);
    }

    // PUT /api/file-names/{id}
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] FileNameUpdateDto dto)
    {
        _logger.LogInformation("Updating file name: {Id}", id);

        var name = await _repository.UpdateAsync(id, dto.Name, HttpContext.RequestAborted);
        if (name == null)
        {
            _logger.LogWarning("File name not found: {Id}", id);
            return NotFound();
        }

        _logger.LogInformation("File name updated: {Id} - {Name}", name.Id, name.Name);
        return Ok(name);
    }

    // DELETE /api/file-names/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        _logger.LogInformation("Deleting file name: {Id}", id);

        if (!await _repository.DeleteAsync(id, HttpContext.RequestAborted))
        {
            _logger.LogWarning("File name not found for deletion: {Id}", id);
            return NotFound();
        }

        return NoContent();
    }
}
