using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pelican.Events.Data;
using Pelican.Events.Models;

namespace Pelican.Events.Controllers;

[Route("api/[controller]")]
[ApiController]
public class FileNamesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<FileNamesController> _logger;

    public FileNamesController(ApplicationDbContext context, ILogger<FileNamesController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET /api/file-names
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var names = await _context.FileNames
            .OrderBy(n => n.Name)
            .Select(n => MapToDto(n))
            .ToListAsync();
        return Ok(names);
    }

    // GET /api/file-names/{id}
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var name = await _context.FileNames.FindAsync(id);
        if (name == null) return NotFound();
        return Ok(MapToDto(name));
    }

    // POST /api/file-names
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] FileNameCreateDto dto)
    {
        _logger.LogInformation("Creating file name: {Name}", dto.Name);

        var name = new FileName { Name = dto.Name };
        _context.FileNames.Add(name);
        await _context.SaveChangesAsync();

        _logger.LogInformation("File name created: {Id} - {Name}", name.Id, name.Name);
        return CreatedAtAction(nameof(GetById), new { id = name.Id }, MapToDto(name));
    }

    // PUT /api/file-names/{id}
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] FileNameUpdateDto dto)
    {
        _logger.LogInformation("Updating file name: {Id}", id);

        var name = await _context.FileNames.FindAsync(id);
        if (name == null)
        {
            _logger.LogWarning("File name not found: {Id}", id);
            return NotFound();
        }

        if (!string.IsNullOrEmpty(dto.Name))
            name.Name = dto.Name;
        name.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation("File name updated: {Id} - {Name}", name.Id, name.Name);
        return Ok(MapToDto(name));
    }

    // DELETE /api/file-names/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        _logger.LogInformation("Deleting file name: {Id}", id);

        var name = await _context.FileNames.FindAsync(id);
        if (name == null)
        {
            _logger.LogWarning("File name not found for deletion: {Id}", id);
            return NotFound();
        }

        _context.FileNames.Remove(name);
        await _context.SaveChangesAsync();

        _logger.LogInformation("File name deleted: {Id} - {Name}", name.Id, name.Name);
        return NoContent();
    }

    private static FileNameDto MapToDto(FileName name)
    {
        return new FileNameDto
        {
            Id = name.Id,
            Name = name.Name,
            CreatedAt = name.CreatedAt,
            UpdatedAt = name.UpdatedAt
        };
    }
}
