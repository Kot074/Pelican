using Pelican.VectorMySQLProxy.DTOs;

namespace Pelican.VectorMySQLProxy.Services.SectionsService;

public interface ISectionsService
{
    Task<List<SectionDto>> GetSectionsAsync();
    Task<SectionDto?> GetSectionByIdAsync(int id);
    Task<SectionDto> CreateSectionAsync(SectionCreateDto dto);
    Task<SectionDto?> UpdateSectionAsync(int id, SectionUpdateDto dto);
    Task<bool> DeleteSectionAsync(int id);
}
