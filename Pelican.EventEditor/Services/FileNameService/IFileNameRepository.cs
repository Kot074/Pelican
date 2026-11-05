using Pelican.Events.Models;

namespace Pelican.Events.Services.FileNameService;

public interface IFileNameRepository
{
    Task<IReadOnlyList<FileNameDto>> GetAllAsync(CancellationToken cancellationToken);
    Task<FileNameDto?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<FileNameDto> CreateAsync(string name, CancellationToken cancellationToken);
    Task<FileNameDto?> UpdateAsync(int id, string? name, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}