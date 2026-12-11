using Microsoft.Extensions.Logging;

namespace CampusEvents.Security;

/// <summary>
/// Bounded security-event schema:
/// occurred_at_utc (logger timestamp) | actor_user_id | action | target_type | target_id | outcome | trace_id.
/// Never pass names, emails, passwords, cookies, rosters or connection details here.
/// </summary>
public static class SecurityEventLog
{
	public const string Template =
		"Security action {Action} by {ActorId} on {TargetType}/{TargetId}: {Outcome}; trace {TraceId}; at {OccurredAtUtc}";

	public static void LogSecurityEvent(this ILogger logger, string action, string? actorId,
		string targetType, string? targetId, string outcome, string traceId, DateTimeOffset occurredAtUtc)
	{
		logger.LogInformation(Template, action, actorId ?? "anonymous", targetType, targetId ?? "none",
			outcome, traceId, occurredAtUtc.UtcDateTime.ToString("O"));
	}
}
