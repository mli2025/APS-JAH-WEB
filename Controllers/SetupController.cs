using Microsoft.AspNetCore.Mvc;
using WAES.PCYH.Web.Models;
using WAES.PCYH.Web.Services;

namespace WAES.PCYH.Web.Controllers;

public sealed class SetupController : Controller
{
    private readonly ProcessSetupService _setup;
    private readonly IScheduleSessionStore _session;

    public SetupController(ProcessSetupService setup, IScheduleSessionStore session)
    {
        _setup = setup;
        _session = session;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Processes = await _setup.ListProcessesAsync(ct).ConfigureAwait(false);
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(int procId, CancellationToken ct)
    {
        var dept = await _setup.GetDeptIdForProcessNumberAsync(procId, ct).ConfigureAwait(false) ?? 0;
        var st = _session.Get();
        st.ProcId = procId;
        st.DeptId = dept;
        _session.Save(st);
        return RedirectToAction("Index", "Schedule");
    }
}
