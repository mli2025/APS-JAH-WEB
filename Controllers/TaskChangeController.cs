using Microsoft.AspNetCore.Mvc;

namespace WAES.PCYH.Web.Controllers;

public sealed class TaskChangeController : Controller
{
    public IActionResult Index(int mode = 0)
    {
        ViewBag.Mode = mode;
        return View();
    }
}
