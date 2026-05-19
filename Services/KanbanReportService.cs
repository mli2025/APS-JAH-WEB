using System.Data;
using Microsoft.Data.SqlClient;
using WAES.PCYH.Web.Infrastructure;

namespace WAES.PCYH.Web.Services;

public sealed class KanbanReportService
{
    private readonly SqlConnectionFactory _db;

    public KanbanReportService(SqlConnectionFactory db) => _db = db;

    public async Task<List<KanbanRowDto>> QueryDetailAsync(
        string itemType,
        string date,
        int classId,
        long deptId,
        CancellationToken ct = default)
    {
        var list = new List<KanbanRowDto>();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand("EXEC p_KanBanReportDetail @a,@b,@c,@d", cn);
        cmd.Parameters.AddWithValue("@a", itemType);
        cmd.Parameters.AddWithValue("@b", date);
        cmd.Parameters.AddWithValue("@c", classId);
        cmd.Parameters.AddWithValue("@d", deptId);
        await using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new KanbanRowDto(
                r.GetStringLoose("HNumber") ?? "",
                r.GetStringLoose("hcd") ?? "",
                r.GetStringLoose("Hxj") ?? "",
                r.GetStringLoose("Hys") ?? "",
                ReadDecimalLoose(r, "hqty"),
                ReadDecimalLoose(r, "hreport")));
        }
        return list;
    }

    private static decimal ReadDecimalLoose(SqlDataReader r, string name)
    {
        try
        {
            var o = r.GetOrdinal(name);
            return r.IsDBNull(o) ? 0 : r.GetDecimal(o);
        }
        catch { return 0; }
    }
}

public sealed record KanbanRowDto(
    string Number,
    string Length,
    string WireSize,
    string Color,
    decimal Qty,
    decimal Reported);
