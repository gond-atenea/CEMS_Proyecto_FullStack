namespace CampusEvents.Security;

/// <summary>
/// Request budget for the anonymous account-form POSTs (Login and Register).
/// The defaults are LAB values; an operator chooses production values from measured traffic.
/// </summary>
public class AccountRateLimitOptions
{
	public const string SectionName = "RateLimiting:AccountPost";
	public const string PolicyName = "account-post";

	public int PermitLimit { get; set; } = 5;

	public int WindowSeconds { get; set; } = 60;
}
