namespace Pelican.Users.Services.ProxyDataService;

public sealed record ProxyUserDto(
    Guid Id,
    string Name,
    string LastName,
    string Patronymic,
    string Email,
    string Phone,
    DateOnly? Birthday,
    string Role,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record ProxyUserCredentialDto(
    Guid Id,
    string Name,
    string LastName,
    string Patronymic,
    string Email,
    string Phone,
    DateOnly? Birthday,
    string PasswordHash,
    string Role,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record ProxyRefreshTokenDto(
    Guid Id,
    Guid UserId,
    string Token,
    string UserIdRef,
    DateTime ExpiresAt,
    DateTime RevokedAt,
    DateTime CreatedAt);

public sealed record ProxyRefreshRotationResult(
    bool Rotated,
    bool RoleChanged,
    bool UserMismatch,
    ProxyUserDto? User,
    ProxyRefreshTokenDto? RefreshToken);

public sealed record ProxyCreateUserRequest(
    Guid Id,
    string Name,
    string LastName,
    string Patronymic,
    string Email,
    string Phone,
    DateOnly? Birthday,
    string PasswordHash,
    string Role,
    DateTime CreatedAt);

public sealed record ProxyUpdateUserRequest(
    string? Name,
    string? LastName,
    string? Patronymic,
    string? Email,
    string? Phone,
    DateOnly? Birthday,
    string? PasswordHash,
    string? Role,
    DateTime UpdatedAt);

public sealed record ProxyCreateRefreshTokenRequest(
    Guid Id,
    Guid UserId,
    string Token,
    string UserIdRef,
    DateTime ExpiresAt,
    DateTime CreatedAt);

public sealed record ProxyRefreshRotationRequest(
    string ExistingToken,
    string ExpectedRole,
    Guid ExpectedUserId,
    ProxyCreateRefreshTokenRequest Replacement);

public sealed record ProxyBootstrapAdminRequest(ProxyCreateUserRequest Admin);
public sealed record ProxyCredentialLookupRequest(string Phone);
public sealed record ProxyRefreshTokenRevokeRequest(string Token, DateTime RevokedAt);