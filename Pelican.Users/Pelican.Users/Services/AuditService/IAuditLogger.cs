namespace Pelican.Users.Services.AuditService;

public interface IAuditLogger
{
    void LogUserAction(Guid actorUserId, string action, Guid targetUserId, string? details = null);
}
