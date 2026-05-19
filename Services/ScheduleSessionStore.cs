using System.Text.Json;
using WAES.PCYH.Web.Models;

namespace WAES.PCYH.Web.Services;

public interface IScheduleSessionStore
{
    ScheduleSessionState Get();
    void Save(ScheduleSessionState state);
}

public sealed class ScheduleSessionStore : IScheduleSessionStore
{
    private const string Key = "__waes_schedule_state";
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly IHttpContextAccessor _http;

    public ScheduleSessionStore(IHttpContextAccessor http) => _http = http;

    public ScheduleSessionState Get()
    {
        var session = _http.HttpContext?.Session;
        if (session == null) return new ScheduleSessionState();
        var json = session.GetString(Key);
        if (string.IsNullOrEmpty(json)) return new ScheduleSessionState();
        try
        {
            return JsonSerializer.Deserialize<ScheduleSessionState>(json, JsonOpts)
                   ?? new ScheduleSessionState();
        }
        catch
        {
            return new ScheduleSessionState();
        }
    }

    public void Save(ScheduleSessionState state)
    {
        var session = _http.HttpContext?.Session;
        if (session == null) return;
        session.SetString(Key, JsonSerializer.Serialize(state, JsonOpts));
    }
}
