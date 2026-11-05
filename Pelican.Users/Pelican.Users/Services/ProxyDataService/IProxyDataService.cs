namespace Pelican.Users.Services.ProxyDataService;

public interface IProxyDataService
{
    Task<IReadOnlyList<ProxyUserDto>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<ProxyUserDto?> GetUserByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<ProxyUserCredentialDto?> GetCredentialsAsync(string phone, CancellationToken cancellationToken = default);
    Task<bool> HasAdminAsync(CancellationToken cancellationToken = default);
    Task<ProxyUserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProxyUserDto?> GetUserAsync(Guid id, string bearerToken, CancellationToken cancellationToken = default);
    Task<ProxyUserDto> CreateUserAsync(ProxyCreateUserRequest request, CancellationToken cancellationToken = default);
    Task<ProxyUserDto> UpdateUserAsync(Guid id, ProxyUpdateUserRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteUserAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> BootstrapAdminAsync(ProxyCreateUserRequest request, CancellationToken cancellationToken = default);
    Task RevokeRefreshTokenAsync(string token, CancellationToken cancellationToken = default);
    Task<ProxyRefreshTokenDto> CreateRefreshTokenAsync(ProxyCreateRefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task<ProxyRefreshRotationResult> RotateRefreshTokenAsync(ProxyRefreshRotationRequest request, CancellationToken cancellationToken = default);
}