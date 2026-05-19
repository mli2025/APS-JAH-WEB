using Microsoft.AspNetCore.Mvc;
using WAES.PCYH.Web.Services;

namespace WAES.PCYH.Web.Controllers;

public sealed class ResourcesController : Controller
{
    private readonly ResourceMaintenanceService _svc;
    private readonly IScheduleSessionStore _session;

    public ResourcesController(ResourceMaintenanceService svc, IScheduleSessionStore session)
    {
        _svc = svc;
        _session = session;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var st = _session.Get();
        ViewBag.ProcId = st.ProcId;
        ViewBag.Rows = await _svc.ListByPositionAsync(st.ProcId, ct).ConfigureAwait(false);
        return View();
    }
}
