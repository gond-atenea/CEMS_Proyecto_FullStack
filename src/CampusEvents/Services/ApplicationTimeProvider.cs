namespace CampusEvents.Services;

/// <summary>
/// Wraps the real clock but reports "local" time in the configured application time zone,
/// so every existing GetLocalNow() call means the same wall-clock time on every server,
/// regardless of the host machine's own time zone.
/// </summary>
public sealed class ApplicationTimeProvider : TimeProvider
{
	private readonly TimeProvider _inner;
	private readonly TimeZoneInfo _applicationZone;

	public ApplicationTimeProvider(TimeProvider inner, TimeZoneInfo applicationZone)
	{
		_inner = inner ?? throw new ArgumentNullException(nameof(inner));
		_applicationZone = applicationZone ?? throw new ArgumentNullException(nameof(applicationZone));
	}

	public override TimeZoneInfo LocalTimeZone => _applicationZone;

	public override DateTimeOffset GetUtcNow() => _inner.GetUtcNow();

	public override long GetTimestamp() => _inner.GetTimestamp();

	public override long TimestampFrequency => _inner.TimestampFrequency;

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
		=> _inner.CreateTimer(callback, state, dueTime, period);
}
