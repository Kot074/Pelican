namespace Pelican.Proxy.PelicanData;

public interface IPelicanDataStorage
{
    Task<IReadOnlyList<PelicanUserDto>> GetUsersAsync(CancellationToken cancellationToken);
    Task<PelicanUserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken);
    Task<PelicanJwtUser?> GetActiveUserAsync(Guid id, CancellationToken cancellationToken);
    Task<PelicanUserCredentialDto?> GetCredentialsAsync(string phone, CancellationToken cancellationToken);
    Task<bool> HasAdminAsync(CancellationToken cancellationToken);
    Task<PelicanUserDto?> GetUserByEmailAsync(string email, CancellationToken cancellationToken);
    Task<PelicanUserDto> CreateUserAsync(CreatePelicanUserRequest request, CancellationToken cancellationToken);
    Task<PelicanUserDto> UpdateUserAsync(Guid id, UpdatePelicanUserRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteUserAsync(Guid id, CancellationToken cancellationToken);
    Task SeedUsersAsync(SeedPelicanUsersRequest request, CancellationToken cancellationToken);
    Task<bool> BootstrapAdminAsync(CreatePelicanUserRequest admin, CancellationToken cancellationToken);
    Task<PelicanRefreshTokenDto?> GetRefreshTokenAsync(string token, CancellationToken cancellationToken);
    Task<PelicanRefreshTokenDto> CreateRefreshTokenAsync(CreatePelicanRefreshTokenRequest request, CancellationToken cancellationToken);
    Task RevokeRefreshTokenAsync(string token, DateTime revokedAt, CancellationToken cancellationToken);
    Task<PelicanRefreshRotationResult> RotateRefreshTokenAsync(RefreshTokenRotationRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<PelicanFileNameDto>> GetFileNamesAsync(CancellationToken cancellationToken);
    Task<PelicanFileNameDto?> GetFileNameAsync(int id, CancellationToken cancellationToken);
    Task<PelicanFileNameDto> CreateFileNameAsync(CreatePelicanFileNameRequest request, CancellationToken cancellationToken);
    Task<PelicanFileNameDto?> UpdateFileNameAsync(int id, UpdatePelicanFileNameRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteFileNameAsync(int id, CancellationToken cancellationToken);
}