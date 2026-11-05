namespace Pelican.Proxy.PelicanData;

public sealed record PelicanUserDto(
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

public sealed record PelicanUserCredentialDto(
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

public sealed record PelicanRefreshTokenDto(
    Guid Id,
    Guid UserId,
    string Token,
    string UserIdRef,
    DateTime ExpiresAt,
    DateTime RevokedAt,
    DateTime CreatedAt);

public sealed record PelicanRefreshRotationResult(
    bool Rotated,
    bool RoleChanged,
    bool UserMismatch,
    PelicanUserDto? User,
    PelicanRefreshTokenDto? RefreshToken);

public sealed record PelicanFileNameDto(int Id, string Name, DateTime CreatedAt, DateTime? UpdatedAt);

public sealed record CreatePelicanUserRequest(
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

public sealed record UpdatePelicanUserRequest(
    string? Name,
    string? LastName,
    string? Patronymic,
    string? Email,
    string? Phone,
    DateOnly? Birthday,
    string? PasswordHash,
    string? Role,
    DateTime UpdatedAt);

public sealed record CreatePelicanRefreshTokenRequest(
    Guid Id,
    Guid UserId,
    string Token,
    string UserIdRef,
    DateTime ExpiresAt,
    DateTime CreatedAt);

public sealed record RefreshTokenRotationRequest(
    string ExistingToken,
    string ExpectedRole,
    Guid ExpectedUserId,
    CreatePelicanRefreshTokenRequest Replacement);

public sealed record CreatePelicanFileNameRequest(string Name);
public sealed record UpdatePelicanFileNameRequest(string? Name, DateTime UpdatedAt);

public sealed record SeedPelicanUsersRequest(IReadOnlyList<CreatePelicanUserRequest> Users);

public sealed record BootstrapAdminRequest(CreatePelicanUserRequest Admin);

public sealed record PelicanJwtOptions(string Issuer, string Audience, string SigningKey);

public sealed record PelicanJwtUser(Guid Id, string Role);
public sealed record RefreshTokenLookupRequest(string Token);

public sealed class PelicanDataConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class PelicanDataValidationException(string message)
    : Exception(message);