using Microsoft.EntityFrameworkCore;
using Pelican.VectorMySQLProxy.Common;
using Pelican.VectorMySQLProxy.Data;
using Pelican.VectorMySQLProxy.DTOs;
using Pelican.VectorMySQLProxy.Models;
using Pelican.VectorMySQLProxy.Services.SectionsService;
using Serilog;
using ILogger = Serilog.ILogger;

namespace Pelican.VectorMySQLProxy.Services.SectionsService;

public class SectionsService : ISectionsService
{
    private readonly VectorMySQLProxyContext _context;
    private readonly ILogger _logger;

    public SectionsService(VectorMySQLProxyContext context, ILogger logger)
    {
        _context = context;
        _logger = logger.ForContext<SectionsService>();
    }

    public async Task<List<SectionDto>> GetSectionsAsync()
    {
        try
        {
            var sections = await _context.JosSections
                .OrderBy(s => s.Ordering)
                .ThenBy(s => s.Id)
                .ToListAsync();

            return sections.Select(ToSectionDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting sections");
            return new List<SectionDto>();
        }
    }

    public async Task<SectionDto?> GetSectionByIdAsync(int id)
    {
        try
        {
            var section = await _context.JosSections.FindAsync(id);
            return section == null ? null : ToSectionDto(section);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting section by id: {Id}", id);
            return null;
        }
    }

    public async Task<SectionDto> CreateSectionAsync(SectionCreateDto dto)
    {
        var section = new JosSection
        {
            Title = dto.Title,
            Name = dto.Title,
            Alias = string.Empty,
            Image = string.Empty,
            Scope = "content",
            ImagePosition = "left",
            Description = "event_editor",
            Published = 1,
            Ordering = 0,
            Access = 0,
            Count = 0,
            Params = "{}"
        };

        _context.JosSections.Add(section);
        await _context.SaveChangesAsync();

        // Генерируем alias после сохранения (когда известен ID)
        section.Alias = AliasGenerator.Generate(section.Id);
        await _context.SaveChangesAsync();

        _logger.Information("Section created: {Id} - {Title} - Alias: {Alias}",
            section.Id, section.Title, section.Alias);
        return ToSectionDto(section);
    }

    public async Task<SectionDto?> UpdateSectionAsync(int id, SectionUpdateDto dto)
    {
        var section = await _context.JosSections.FindAsync(id);
        if (section == null)
            return null;

        if (dto.Title != null)
        {
            section.Title = dto.Title;
            section.Name = dto.Title;
            section.Alias = AliasGenerator.Generate(section.Id);
        }
        if (dto.Alias != null)
            section.Alias = dto.Alias;
        if (dto.Published.HasValue)
            section.Published = (sbyte)dto.Published.Value;
        if (dto.Ordering.HasValue)
            section.Ordering = dto.Ordering.Value;

        await _context.SaveChangesAsync();

        _logger.Information("Section updated: {Id}", id);
        return ToSectionDto(section);
    }

    public async Task<bool> DeleteSectionAsync(int id)
    {
        try
        {
            var section = await _context.JosSections.FindAsync(id);
            if (section == null)
                return false;

            _context.JosSections.Remove(section);
            await _context.SaveChangesAsync();

            _logger.Information("Section deleted: {Id}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting section: {Id}", id);
            return false;
        }
    }

    private static SectionDto ToSectionDto(JosSection section)
    {
        return new SectionDto(
            Id: section.Id,
            Title: section.Title
        );
    }
}
