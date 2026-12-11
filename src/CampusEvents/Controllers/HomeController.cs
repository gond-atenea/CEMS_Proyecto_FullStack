using System.Diagnostics;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Controllers;

public class HomeController : Controller
{
	public IActionResult Index()
	{
		return View();
	}

	public IActionResult Privacy()
	{
		return View();
	}

	// Reached by UseExceptionHandler("/Home/Error") for GET and POST failures outside Development.
	// It reads NO fault details from the request, never caches, and always states HTTP 500.
	[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
	public IActionResult Error()
	{
		Response.StatusCode = StatusCodes.Status500InternalServerError;
		return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
	}
}