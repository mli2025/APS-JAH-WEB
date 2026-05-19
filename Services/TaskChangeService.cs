using Microsoft.Data.SqlClient;
using WAES.PCYH.Web.Infrastructure;

namespace WAES.PCYH.Web.Services;

public sealed class TaskChangeService
{
    private readonly SqlConnectionFactory _db;

    public TaskChangeService(SqlConnectionFactory db) => _db = db;

    public async Task ExecuteChangeMachineAsync(
        IReadOnlyList<List<string?>> rows,
        long newResourceId,
        int procId,
        CancellationToken ct = default)
    {
        if (procId != ResourceTypeIds.Qzd) return;
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            var id = ScheduleCols.Get(row, ScheduleCols.InterId);
            if (string.IsNullOrEmpty(id)) continue;
            await using var cmd = new SqlCommand(
                "update sc_processplanbill_mes set hresourceid=@rid where hstatus=30 and hinterid=@id", cn);
            cmd.Parameters.AddWithValue("@rid", newResourceId);
            cmd.Parameters.AddWithValue("@id", long.Parse(id, System.Globalization.CultureInfo.InvariantCulture));
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task ExecuteDeleteTerminalAsync(
        IReadOnlyList<List<string?>> rows,
        string terminal,
        bool singleEnd,
        CancellationToken ct = default)
    {
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            var id = ScheduleCols.Get(row, ScheduleCols.InterId);
            if (string.IsNullOrEmpty(id)) continue;
            var gx1 = ScheduleCols.Get(row, ScheduleCols.ItemGx1);
            var gx2 = ScheduleCols.Get(row, ScheduleCols.ItemGx2);
            var dz1 = ScheduleCols.Get(row, ScheduleCols.ItemDz1);
            var dz2 = ScheduleCols.Get(row, ScheduleCols.ItemDz2);
            if (singleEnd)
            {
                if (dz1 == terminal && gx1 == "自动")
                    await SetGxAsync(cn, id, 1, ct).ConfigureAwait(false);
                else if (dz2 == terminal && gx2 == "自动")
                    await SetGxAsync(cn, id, 2, ct).ConfigureAwait(false);
            }
            else
            {
                if (dz1 == terminal && gx1 == "自动")
                    await SetGxAsync(cn, id, 1, ct).ConfigureAwait(false);
                if (dz2 == terminal && gx2 == "自动")
                    await SetGxAsync(cn, id, 2, ct).ConfigureAwait(false);
            }
        }
    }

    public async Task ExecuteDeleteSealAsync(
        IReadOnlyList<List<string?>> rows,
        string seal,
        CancellationToken ct = default)
    {
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            var id = ScheduleCols.Get(row, ScheduleCols.InterId);
            if (string.IsNullOrEmpty(id)) continue;
            if (ScheduleCols.Get(row, ScheduleCols.ItemMfs1) == seal && ScheduleCols.Get(row, ScheduleCols.ItemGx1) == "自动")
                await SetGxAsync(cn, id, 1, ct).ConfigureAwait(false);
            if (ScheduleCols.Get(row, ScheduleCols.ItemMfs2) == seal && ScheduleCols.Get(row, ScheduleCols.ItemGx2) == "自动")
                await SetGxAsync(cn, id, 2, ct).ConfigureAwait(false);
        }
    }

    private static async Task SetGxAsync(SqlConnection cn, string id, int which, CancellationToken ct)
    {
        var sql = which == 1
            ? "update sc_processplanbill_mes set hitemgx1=N'手动' where hstatus=30 and hinterid=@id"
            : "update sc_processplanbill_mes set hitemgx2=N'手动' where hstatus=30 and hinterid=@id";
        await using var cmd = new SqlCommand(sql, cn);
        cmd.Parameters.AddWithValue("@id", long.Parse(id, System.Globalization.CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
