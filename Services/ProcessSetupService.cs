using System.Data;
using Microsoft.Data.SqlClient;
using WAES.PCYH.Web.Infrastructure;

namespace WAES.PCYH.Web.Services;

public sealed class ProcessSetupService
{
    private readonly SqlConnectionFactory _db;

    public ProcessSetupService(SqlConnectionFactory db) => _db = db;

    public async Task<List<(long Id, string Number)>> ListDepartmentsAsync(CancellationToken ct = default)
    {
        var list = new List<(long, string)>();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand("select HItemID, HNumber from Gy_Department order by HItemID", cn);
        await using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
            list.Add((r.GetInt64(0), r.GetString(1)));
        return list;
    }

    public async Task<List<(long Number, string Name, long DeptId)>> ListProcessesAsync(CancellationToken ct = default)
    {
        var list = new List<(long, string, long)>();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand("select HNumber, HName, HDeptID from Gy_Process order by HItemID", cn);
        await using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
        {
            long num = 0;
            long.TryParse(Convert.ToString(r.GetValue(0), System.Globalization.CultureInfo.InvariantCulture), out num);
            list.Add((num, r.GetString(1), r.IsDBNull(2) ? 0 : r.GetInt64(2)));
        }
        return list;
    }

    public async Task<long?> GetDeptIdForProcessNumberAsync(long procNumber, CancellationToken ct = default)
    {
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand("select HDeptID from Gy_Process where HNumber=@n", cn);
        cmd.Parameters.AddWithValue("@n", procNumber.ToString());
        var o = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        if (o == null || o == DBNull.Value) return null;
        return Convert.ToInt64(o, System.Globalization.CultureInfo.InvariantCulture);
    }
}
