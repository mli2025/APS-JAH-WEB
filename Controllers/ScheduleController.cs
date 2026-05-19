using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WAES.PCYH.Web.Models;
using WAES.PCYH.Web.Services;

namespace WAES.PCYH.Web.Controllers;

public sealed class ScheduleController : Controller
{
    private readonly IScheduleSessionStore _session;
    private readonly MesAppOptions _opt;

    public ScheduleController(IScheduleSessionStore session, IOptions<MesAppOptions> opt)
    {
        _session = session;
        _opt = opt.Value;
    }

    public IActionResult Index()
    {
        var st = _session.Get();
        ViewBag.ProcId = st.ProcId;
        ViewBag.DeptId = st.DeptId;
        ViewBag.ChartBoardBase = _opt.ChartBoardBaseUrl;
        ViewBag.HeadersPipeline = ScheduleCols.HeadersPipeline();
        ViewBag.HeadersDb = ScheduleCols.HeadersDbGrid();
        ViewBag.HeadersPipelineJson = System.Text.Json.JsonSerializer.Serialize(ScheduleCols.HeadersPipeline());
        ViewBag.HeadersDbJson = System.Text.Json.JsonSerializer.Serialize(ScheduleCols.HeadersDbGrid());
        return View();
    }
}
