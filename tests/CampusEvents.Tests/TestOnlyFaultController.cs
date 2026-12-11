using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Tests;

/// <summary>
/// Controlled unexpected fault, registered ONLY in integration-test hosts (test assembly application part).
/// The production application has no fault route. The message contains fake "secret" markers so the
/// tests can prove that exception details never reach the browser.
/// </summary>
[Route("__test-only/fault")]
public sealed class TestOnlyFaultController : Controller
{
	public const string SecretMarker = "L9-FAULT-DETAIL Server=tcp:secret-sql.example;Password=NotARealPassword9";

	[HttpGet]
	[HttpPost]
	public IActionResult Throw()
	{
		throw new InvalidOperationException(SecretMarker);
	}
}
