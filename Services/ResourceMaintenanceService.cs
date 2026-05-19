using Microsoft.Data.SqlClient;
using WAES.PCYH.Web.Infrastructure;

namespace WAES.PCYH.Web.Services;

public sealed class ResourceMaintenanceService
{
    private readonly SqlConnectionFactory _db;

    public ResourceMaintenanceService(SqlConnectionFactory db) => _db = db;

    public async Task<List<ResourceRowDto>> ListByPositionAsync(int procId, CancellationToken ct = default)
    {
        var list = new List<ResourceRowDto>();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand(
            "select HInterID, HNumber, HName, HStopFlag from gy_resource where HPositionID=@p order by hnumber", cn);
        cmd.Parameters.AddWithValue("@p", procId);
        await using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ResourceRowDto(
                r.GetInt64(0),
                r.GetString(1),
                r.GetString(2),
                !r.IsDBNull(3) && Convert.ToInt32(r.GetValue(3)) != 0));
        }
        return list;
    }

    public async Task SetStopFlagAsync(long resourceId, bool stopped, CancellationToken ct = default)
    {
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand("update gy_resource set HStopflag=@f where HInterID=@id", cn);
        cmd.Parameters.AddWithValue("@f", stopped ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", resourceId);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}

public sealed record ResourceRowDto(long Id, string Number, string Name, bool Stopped);
