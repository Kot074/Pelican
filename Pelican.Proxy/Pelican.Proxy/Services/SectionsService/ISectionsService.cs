using Pelican.Proxy.DTOs;

namespace Pelican.Proxy.Services.SectionsService;

public interface ISectionsService
{
    Task<List<SectionDto>> GetSectionsAsync();
    Task<SectionDto?> GetSectionByIdAsync(int id);
    Task<SectionDto> CreateSectionAsync(SectionCreateDto dto);
    Task<SectionDto?> UpdateSectionAsync(int id, SectionUpdateDto dto);
    Task<bool> DeleteSectionAsync(int id);
}
