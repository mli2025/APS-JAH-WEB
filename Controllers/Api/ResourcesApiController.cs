using Microsoft.AspNetCore.Mvc;
using WAES.PCYH.Web.Services;

namespace WAES.PCYH.Web.Controllers.Api;

[ApiController]
[IgnoreAntiforgeryToken]
[Route("api/resources")]
public sealed class ResourcesApiController : ControllerBase
{
    private readonly ResourceMaintenanceService _svc;
    private readonly IScheduleSessionStore _session;

    public ResourcesApiController(ResourceMaintenanceService svc, IScheduleSessionStore session)
    {
        _svc = svc;
        _session = session;
    }

    [HttpGet("list")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var st = _session.Get();
        return Ok(await _svc.ListByPositionAsync(st.ProcId, ct).ConfigureAwait(false));
    }

    [HttpPost("stop")]
    public async Task<IActionResult> Stop([FromBody] StopDto body, CancellationToken ct)
    {
        await _svc.SetStopFlagAsync(body.Id, body.Stopped, ct).ConfigureAwait(false);
        return Ok(new { ok = true });
    }

    public sealed class StopDto
    {
        public long Id { get; set; }
        public bool Stopped { get; set; }
    }
}
