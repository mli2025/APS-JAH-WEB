using Microsoft.AspNetCore.Mvc;
using WAES.PCYH.Web.Services;

namespace WAES.PCYH.Web.Controllers;

public sealed class ReportController : Controller
{
    private readonly KanbanReportService _svc;
    private readonly IScheduleSessionStore _session;

    public ReportController(KanbanReportService svc, IScheduleSessionStore session)
    {
        _svc = svc;
        _session = session;
    }

    public IActionResult Kanban() => View();

    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> KanbanQuery(string itemType, string date, int classId, CancellationToken ct)
    {
        var st = _session.Get();
        var rows = await _svc.QueryDetailAsync(itemType, date, classId, st.DeptId, ct).ConfigureAwait(false);
        return Json(new { code = 0, data = rows });
    }
}
