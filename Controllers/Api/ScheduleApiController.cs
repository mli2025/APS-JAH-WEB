using Microsoft.AspNetCore.Mvc;
using WAES.PCYH.Web.Models;
using WAES.PCYH.Web.Services;

namespace WAES.PCYH.Web.Controllers.Api;

[ApiController]
[IgnoreAntiforgeryToken]
[Route("api/schedule")]
public sealed class ScheduleApiController : ControllerBase
{
    private readonly IScheduleSessionStore _session;
    private readonly SchedulePipelineService _pipeline;
    private readonly TaskChangeService _taskChange;

    public ScheduleApiController(
        IScheduleSessionStore session,
        SchedulePipelineService pipeline,
        TaskChangeService taskChange)
    {
        _session = session;
        _pipeline = pipeline;
        _taskChange = taskChange;
    }

    [HttpGet("session")]
    public IActionResult GetSession() => Ok(_session.Get());

    [HttpPost("session")]
    public IActionResult PostSession([FromBody] ScheduleSessionState body)
    {
        var cur = _session.Get();
        cur.ProcId = body.ProcId;
        cur.DeptId = body.DeptId;
        cur.Dzx = body.Dzx;
        cur.PipelineDateFrom = body.PipelineDateFrom;
        cur.PipelineDateTo = body.PipelineDateTo;
        cur.DbGridDate = body.DbGridDate;
        cur.DbFilter = body.DbFilter ?? new DbGridFilterState();
        _session.Save(cur);
        return Ok(new { ok = true });
    }

    [HttpGet("grid/{index:int}")]
    public IActionResult GetGrid(int index)
    {
        var st = _session.Get();
        if (index is >= 0 and <= 5)
            return Ok(st.PipelineGrids[index]);
        if (index == 99)
            return Ok(st.DbGrid);
        return BadRequest();
    }

    [HttpPost("load-source")]
    public async Task<IActionResult> LoadSource(CancellationToken ct)
    {
        await _pipeline.LoadPlanSourceAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("split-need")]
    public async Task<IActionResult> SplitNeed(CancellationToken ct)
    {
        await _pipeline.SplitNeedAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("sort-plan")]
    public async Task<IActionResult> SortPlan(CancellationToken ct)
    {
        await _pipeline.SortPlanAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("set-resource")]
    public async Task<IActionResult> SetResource(CancellationToken ct)
    {
        await _pipeline.SetResourceAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("set-shifts")]
    public async Task<IActionResult> SetShifts(CancellationToken ct)
    {
        await _pipeline.SetShiftsAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("final")]
    public async Task<IActionResult> Final(CancellationToken ct)
    {
        await _pipeline.FinalConfirmAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("pipeline-full")]
    public async Task<IActionResult> PipelineFull(CancellationToken ct)
    {
        await _pipeline.RunFullPipelineAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("save")]
    public async Task<IActionResult> Save(CancellationToken ct)
    {
        try
        {
            await _pipeline.SaveDataAsync(ct).ConfigureAwait(false);
            return Ok(_session.Get());
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("db-load")]
    public async Task<IActionResult> DbLoad([FromBody] DbGridFilterState? filter, CancellationToken ct)
    {
        var st = _session.Get();
        if (filter != null) st.DbFilter = filter;
        _session.Save(st);
        await _pipeline.LoadDbGridAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("db-load-manual")]
    public async Task<IActionResult> DbLoadManual([FromBody] DbGridFilterState? filter, CancellationToken ct)
    {
        var st = _session.Get();
        if (filter != null) st.DbFilter = filter;
        st.DbFilter.UseManualView = true;
        _session.Save(st);
        await _pipeline.LoadDbGridManualAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("db-resort")]
    public async Task<IActionResult> DbResort(CancellationToken ct)
    {
        await _pipeline.ReSortDbAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("graphic-refresh")]
    public async Task<IActionResult> GraphicRefresh(CancellationToken ct)
    {
        await _pipeline.RefreshGraphicAsync(ct).ConfigureAwait(false);
        return Ok(_session.Get());
    }

    [HttpPost("task-change")]
    public async Task<IActionResult> TaskChange([FromBody] TaskChangeRequest req, CancellationToken ct)
    {
        var st = _session.Get();
        var rows = req.Rows ?? st.DbGrid;
        switch (req.Mode)
        {
            case 0:
                if (req.ResourceId is null) return BadRequest("ResourceId required");
                await _taskChange.ExecuteChangeMachineAsync(rows, req.ResourceId.Value, st.ProcId, ct).ConfigureAwait(false);
                break;
            case 1:
                if (string.IsNullOrEmpty(req.PickValue)) return BadRequest("Terminal required");
                await _taskChange.ExecuteDeleteTerminalAsync(rows, req.PickValue, false, ct).ConfigureAwait(false);
                break;
            case 2:
                if (string.IsNullOrEmpty(req.PickValue)) return BadRequest("Seal required");
                await _taskChange.ExecuteDeleteSealAsync(rows, req.PickValue, ct).ConfigureAwait(false);
                break;
            case 3:
                if (string.IsNullOrEmpty(req.PickValue)) return BadRequest("Terminal required");
                await _taskChange.ExecuteDeleteTerminalAsync(rows, req.PickValue, true, ct).ConfigureAwait(false);
                break;
            default:
                return BadRequest("Invalid mode");
        }
        return Ok(new { ok = true });
    }

    [HttpGet("chart-url")]
    public IActionResult ChartUrl([FromQuery] int reportKey, [FromQuery] DateTime d, [FromQuery] int resourceListIndex)
    {
        var st = _session.Get();
        var url = _pipeline.BuildChartBoardUrl(reportKey, d, resourceListIndex, st.DeptId);
        return Ok(new { url });
    }

    public sealed class TaskChangeRequest
    {
        public int Mode { get; set; }
        public long? ResourceId { get; set; }
        public string? PickValue { get; set; }
        public List<List<string?>>? Rows { get; set; }
    }
}
