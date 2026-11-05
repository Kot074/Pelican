using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace Pelican.Proxy.PelicanData;

public sealed class PelicanDataStorage(PelicanDataDbContext context) : IPelicanDataStorage
{
    public async Task<IReadOnlyList<PelicanUserDto>> GetUsersAsync(CancellationToken cancellationToken) =>
        await context.Users.AsNoTracking().OrderBy(user => user.Phone)
            .Select(user => ToDto(user)).ToListAsync(cancellationToken);

    public async Task<PelicanUserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        return user is null ? null : ToDto(user);
    }

    public async Task<PelicanJwtUser?> GetActiveUserAsync(Guid id, CancellationToken cancellationToken) =>
        await context.Users.AsNoTracking().Where(user => user.Id == id)
            .Select(user => new PelicanJwtUser(user.Id, user.Role)).FirstOrDefaultAsync(cancellationToken);

    public async Task<PelicanUserCredentialDto?> GetCredentialsAsync(string phone, CancellationToken cancellationToken)
    {
        var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Phone == phone, cancellationToken);
        return user is null ? null : ToCredentials(user);
    }

    public async Task<bool> HasAdminAsync(CancellationToken cancellationToken)
    {
        return await context.Users.AsNoTracking().AnyAsync(user => user.Role == "Admin", cancellationToken);
    }

    public async Task<PelicanUserDto?> GetUserByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Email == email, cancellationToken);
        return user is null ? null : ToDto(user);
    }

    public async Task<PelicanUserDto> CreateUserAsync(CreatePelicanUserRequest request, CancellationToken cancellationToken)
    {
        ValidateUserRequest(request, requireNameFields: true);
        await EnsureUniqueUserAsync(request.Phone, request.Email, null, cancellationToken);
        var entity = new PelicanUserEntity
        {
            Name = request.Name,
            LastName = request.LastName,
            Patronymic = request.Patronymic,
            Email = request.Email,
            Phone = request.Phone,
            Birthday = request.Birthday,
            PasswordHash = request.PasswordHash,
            Role = request.Role,
            CreatedAt = request.CreatedAt
        };
        context.Users.Add(entity);
        await SaveChangesWithConflictMappingAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<PelicanUserDto> UpdateUserAsync(Guid id, UpdatePelicanUserRequest request, CancellationToken cancellationToken)
    {
        var user = await context.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");
        ValidateUserPatch(request);
        await EnsureUniqueUserAsync(request.Phone ?? user.Phone, request.Email ?? user.Email, id, cancellationToken);
        if (request.Name is not null) user.Name = request.Name;
        if (request.LastName is not null) user.LastName = request.LastName;
        if (request.Patronymic is not null) user.Patronymic = request.Patronymic;
        if (request.Email is not null) user.Email = request.Email;
        if (request.Phone is not null) user.Phone = request.Phone;
        if (request.PasswordHash is not null) user.PasswordHash = request.PasswordHash;
        if (request.Role is not null) user.Role = request.Role;
        if (request.Birthday.HasValue) user.Birthday = request.Birthday;
        user.UpdatedAt = request.UpdatedAt;
        await SaveChangesWithConflictMappingAsync(cancellationToken);
        return ToDto(user);
    }

    public async Task<bool> DeleteUserAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var user = await context.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        if (user is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        if (user.Role == "Admin" && await context.Users.CountAsync(candidate => candidate.Role == "Admin", cancellationToken) <= 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new PelicanDataConflictException("Нельзя удалить единственного администратора в системе");
        }

        context.Users.Remove(user);
        try
        {
            await SaveChangesWithConflictMappingAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task SeedUsersAsync(SeedPelicanUsersRequest request, CancellationToken cancellationToken)
    {
        foreach (var seed in request.Users)
        {
            ValidateUserRequest(seed, requireNameFields: false);
            var existingById = await context.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == seed.Id, cancellationToken);
            if (existingById is not null)
            {
                if (existingById.Phone != seed.Phone || existingById.Email != seed.Email)
                    throw new PelicanDataConflictException("Seed user ID already exists with different identity data.");
                continue;
            }
            await EnsureUniqueUserAsync(seed.Phone, seed.Email, null, cancellationToken);
            context.Users.Add(new PelicanUserEntity
            {
                Id = seed.Id, Name = seed.Name, LastName = seed.LastName, Patronymic = seed.Patronymic,
                Email = seed.Email, Phone = seed.Phone, Birthday = seed.Birthday, PasswordHash = seed.PasswordHash,
                Role = seed.Role, CreatedAt = seed.CreatedAt
            });
        }
        await SaveChangesWithConflictMappingAsync(cancellationToken);
    }

    public async Task<bool> BootstrapAdminAsync(CreatePelicanUserRequest admin, CancellationToken cancellationToken)
    {
        if (!string.Equals(admin.Role, "Admin", StringComparison.Ordinal))
            throw new PelicanDataValidationException("Bootstrap account must have the Admin role.");

        ValidateUserRequest(admin, requireNameFields: true);
        await using var transaction = await context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

        if (await context.Users.AnyAsync(user => user.Role == "Admin", cancellationToken))
        {
            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        await EnsureUniqueUserAsync(admin.Phone, admin.Email, null, cancellationToken);
        context.Users.Add(new PelicanUserEntity
        {
            Id = admin.Id, Name = admin.Name, LastName = admin.LastName, Patronymic = admin.Patronymic,
            Email = admin.Email, Phone = admin.Phone, Birthday = admin.Birthday, PasswordHash = admin.PasswordHash,
            Role = admin.Role, CreatedAt = admin.CreatedAt
        });

        try
        {
            await SaveChangesWithConflictMappingAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (PelicanDataConflictException)
        {
            await transaction.RollbackAsync(cancellationToken);
            var addedAdmin = context.Users.Local.SingleOrDefault(user => user.Id == admin.Id);
            if (addedAdmin is not null)
                context.Entry(addedAdmin).State = EntityState.Detached;

            if (await context.Users.AsNoTracking().AnyAsync(user => user.Role == "Admin", cancellationToken))
                return false;

            throw;
        }
    }

    public async Task<PelicanRefreshTokenDto?> GetRefreshTokenAsync(string token, CancellationToken cancellationToken)
    {
        var entity = await context.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(item => item.Token == token, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<PelicanRefreshTokenDto> CreateRefreshTokenAsync(CreatePelicanRefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var entity = new PelicanRefreshTokenEntity
        {
            Id = request.Id, UserId = request.UserId, Token = request.Token, UserIdRef = request.UserIdRef,
            ExpiresAt = request.ExpiresAt, CreatedAt = request.CreatedAt, RevokedAt = DateTime.MinValue
        };
        context.RefreshTokens.Add(entity);
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task RevokeRefreshTokenAsync(string token, DateTime revokedAt, CancellationToken cancellationToken)
    {
        var entity = await context.RefreshTokens.FirstOrDefaultAsync(item => item.Token == token, cancellationToken);
        if (entity is null) return;
        entity.RevokedAt = revokedAt;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<PelicanRefreshRotationResult> RotateRefreshTokenAsync(RefreshTokenRotationRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var existing = await context.RefreshTokens.Include(token => token.User)
            .FirstOrDefaultAsync(token => token.Token == request.ExistingToken, cancellationToken);
        var now = DateTime.UtcNow;
        if (existing is null || existing.RevokedAt != DateTime.MinValue || existing.ExpiresAt <= now)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new PelicanRefreshRotationResult(false, false, false, null, null);
        }

        var user = existing.User;
        if (user is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new PelicanRefreshRotationResult(false, false, false, null, null);
        }
        existing.RevokedAt = now;
        if (existing.UserId != request.ExpectedUserId)
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new PelicanRefreshRotationResult(false, false, true, ToDto(user), null);
        }
        if (user.Role != request.ExpectedRole)
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new PelicanRefreshRotationResult(false, true, false, ToDto(user), null);
        }

        var replacement = request.Replacement;
        if (replacement.UserId != user.Id)
            throw new InvalidOperationException("Replacement refresh token owner does not match.");
        var newToken = new PelicanRefreshTokenEntity
        {
            Id = replacement.Id, UserId = replacement.UserId, Token = replacement.Token,
            UserIdRef = replacement.UserIdRef, ExpiresAt = replacement.ExpiresAt,
            CreatedAt = replacement.CreatedAt, RevokedAt = DateTime.MinValue
        };
        context.RefreshTokens.Add(newToken);
        await SaveChangesWithConflictMappingAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PelicanRefreshRotationResult(true, false, false, ToDto(user), ToDto(newToken));
    }

    public async Task<IReadOnlyList<PelicanFileNameDto>> GetFileNamesAsync(CancellationToken cancellationToken) =>
        await context.FileNames.AsNoTracking().OrderBy(item => item.Name)
            .Select(item => ToDto(item)).ToListAsync(cancellationToken);

    public async Task<PelicanFileNameDto?> GetFileNameAsync(int id, CancellationToken cancellationToken)
    {
        var entity = await context.FileNames.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<PelicanFileNameDto> CreateFileNameAsync(CreatePelicanFileNameRequest request, CancellationToken cancellationToken)
    {
        ValidateFileName(request.Name);
        if (await context.FileNames.AnyAsync(item => item.Name == request.Name, cancellationToken))
            throw new PelicanDataConflictException("File name already exists.");
        var entity = new PelicanFileNameEntity { Name = request.Name, CreatedAt = DateTime.UtcNow };
        context.FileNames.Add(entity);
        await SaveChangesWithConflictMappingAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<PelicanFileNameDto?> UpdateFileNameAsync(int id, UpdatePelicanFileNameRequest request, CancellationToken cancellationToken)
    {
        var entity = await context.FileNames.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entity is null) return null;
        if (!string.IsNullOrEmpty(request.Name))
        {
            ValidateFileName(request.Name);
            if (await context.FileNames.AnyAsync(item => item.Id != id && item.Name == request.Name, cancellationToken))
                throw new PelicanDataConflictException("File name already exists.");
        }
        if (!string.IsNullOrEmpty(request.Name)) entity.Name = request.Name;
        entity.UpdatedAt = request.UpdatedAt;
        await SaveChangesWithConflictMappingAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<bool> DeleteFileNameAsync(int id, CancellationToken cancellationToken)
    {
        var entity = await context.FileNames.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entity is null) return false;
        context.FileNames.Remove(entity);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static PelicanUserDto ToDto(PelicanUserEntity user) => new(user.Id, user.Name, user.LastName, user.Patronymic,
        user.Email, user.Phone, user.Birthday, user.Role, user.CreatedAt, user.UpdatedAt);

    private static PelicanUserCredentialDto ToCredentials(PelicanUserEntity user) => new(user.Id, user.Name, user.LastName,
        user.Patronymic, user.Email, user.Phone, user.Birthday, user.PasswordHash, user.Role, user.CreatedAt, user.UpdatedAt);

    private static PelicanRefreshTokenDto ToDto(PelicanRefreshTokenEntity token) => new(token.Id, token.UserId,
        token.Token, token.UserIdRef, token.ExpiresAt, token.RevokedAt, token.CreatedAt);

    private static PelicanFileNameDto ToDto(PelicanFileNameEntity entity) => new(entity.Id, entity.Name, entity.CreatedAt, entity.UpdatedAt);

    private async Task EnsureUniqueUserAsync(string phone, string email, Guid? excludedId, CancellationToken cancellationToken)
    {
        if (await context.Users.AnyAsync(user => user.Phone == phone && user.Id != excludedId, cancellationToken))
            throw new PelicanDataConflictException("Phone number already exists.");
        if (await context.Users.AnyAsync(user => user.Email == email && user.Id != excludedId, cancellationToken))
            throw new PelicanDataConflictException("Email address already exists.");
    }

    private static void ValidateUserRequest(CreatePelicanUserRequest request, bool requireNameFields)
    {
        if (request.Id == Guid.Empty || string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length > 64
            || string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 255
            || string.IsNullOrWhiteSpace(request.PasswordHash) || request.PasswordHash.Length > 255
            || string.IsNullOrWhiteSpace(request.Role) || request.Role.Length > 64
            || request.Name.Length > 255 || request.LastName.Length > 255 || request.Patronymic.Length > 255
            || (requireNameFields && (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.LastName))))
            throw new PelicanDataValidationException("User data is invalid or exceeds supported storage lengths.");
    }

    private static void ValidateUserPatch(UpdatePelicanUserRequest request)
    {
        if (request.Name?.Length > 255 || request.LastName?.Length > 255 || request.Patronymic?.Length > 255
            || request.Email?.Length > 255 || request.Phone?.Length > 64 || request.PasswordHash?.Length > 255
            || request.Role?.Length > 64)
            throw new PelicanDataValidationException("User data exceeds supported storage lengths.");
    }

    private static void ValidateFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255)
            throw new PelicanDataValidationException("File name must contain 1 to 255 characters.");
    }

    private async Task SaveChangesWithConflictMappingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new PelicanDataConflictException("A unique storage value already exists.", exception);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is MySqlException mysqlException && mysqlException.Number == 1062) return true;
        }
        return false;
    }
}