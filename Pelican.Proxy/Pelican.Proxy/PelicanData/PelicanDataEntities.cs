namespace Pelican.Proxy.PelicanData;

public sealed class PelicanUserEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Patronymic { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public DateOnly? Birthday { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public ICollection<PelicanRefreshTokenEntity> RefreshTokens { get; set; } = [];
}

public sealed class PelicanRefreshTokenEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public PelicanUserEntity User { get; set; } = null!;
    public string Token { get; set; } = string.Empty;
    public string UserIdRef { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime RevokedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class PelicanFileNameEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
