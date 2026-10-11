using Serilog;

namespace Pelican.Users.Services.AuditService;

public class AuditLogger : IAuditLogger
{
    public void LogUserAction(Guid actorUserId, string action, Guid targetUserId, string? details = null)
    {
        Log.Information("{ActorUserId} performed {Action} on user {TargetUserId}. {Details}",
            actorUserId, action, targetUserId, details ?? string.Empty);
    }
}
