using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Tests;

/// <summary>Throws a deliberately sensitive-looking exception to verify the safe 500 response.</summary>
[ApiController]
[Route("__test-only/fault")]
public sealed class TestOnlyFaultController : ControllerBase
{
	[HttpGet]
	public IActionResult Get()
	{
		throw new InvalidOperationException("SECRET-CONNECTION-STRING Server=prod;Password=hunter2");
	}
}
