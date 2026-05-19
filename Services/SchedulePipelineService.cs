using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using WAES.PCYH.Web.Infrastructure;
using WAES.PCYH.Web.Models;

namespace WAES.PCYH.Web.Services;

public sealed class SchedulePipelineService
{
    private readonly SqlConnectionFactory _db;
    private readonly IScheduleSessionStore _session;
    private readonly MesAppOptions _opt;

    public SchedulePipelineService(
        SqlConnectionFactory db,
        IScheduleSessionStore session,
        IOptions<MesAppOptions> opt)
    {
        _db = db;
        _session = session;
        _opt = opt.Value;
    }

    public async Task LoadPlanSourceAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        st.PipelineGrids[1].Clear();
        await using var cmd = new SqlCommand("p_LoadData", cn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@ProcID", st.ProcId);
        cmd.Parameters.AddWithValue("@dtpDate", st.PipelineDateFrom);
        cmd.Parameters.AddWithValue("@dtpEndDate", st.PipelineDateTo);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var byItem = new Dictionary<string, List<string?>>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            var itemNo = reader.GetStringLoose("HItemNumber") ?? "";
            var row = new List<string?> { null, null, null, null, null };
            row[0] = reader.GetStringLoose("HItemID");
            row[1] = itemNo;
            row[2] = reader.GetStringLoose("HBatchNumber");
            row[3] = reader.GetStringLoose("HDate");
            row[4] = reader.GetStringLoose("HPlanQty");
            if (!byItem.TryGetValue(itemNo, out var list))
            {
                list = row;
                byItem[itemNo] = list;
                st.PipelineGrids[1].Add(list);
            }
            else
            {
                list[0] = row[0];
                list[2] = row[2];
                list[3] = row[3];
                list[4] = row[4];
            }
        }
        _session.Save(st);
    }

    public async Task SplitNeedAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        st.PipelineGrids[2].Clear();
        foreach (var src in st.PipelineGrids[1])
        {
            if (src.Count < 5) continue;
            if (!double.TryParse(src[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var qty) || qty == 0)
                continue;
            var id = src[0] ?? "";
            var date = src[3] ?? "";
            var batch = src[2] ?? "";
            await SplitNeedExpendAsync(cn, st.ProcId, id, qty, date, batch, st.PipelineGrids[2], ct).ConfigureAwait(false);
        }
        _session.Save(st);
    }

    private static async Task SplitNeedExpendAsync(
        SqlConnection cn,
        int procId,
        string s,
        double qty,
        string sDate,
        string sBatchNumber,
        List<List<string?>> target,
        CancellationToken ct)
    {
        await using var cmd = new SqlCommand("P_GetItemBom_PositionID", cn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@p0", s);
        cmd.Parameters.AddWithValue("@p1", procId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            var loopId = reader.GetStringLoose("回路物料ID") ?? "";
            var loopCode = reader.GetStringLoose("回路编码") ?? "";
            var yong = reader.GetValueLoose("用量");
            var remark = reader.GetStringLoose("HRemark12") ?? "";
            double yQty = 0;
            if (yong != null)
                double.TryParse(Convert.ToString(yong, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out yQty);

            var r = target.FindIndex(row => row.Count > 0 && row[0] == loopId);
            if (r < 0)
            {
                var nr = new List<string?> { loopId, loopCode, sBatchNumber, sDate, "0", remark };
                target.Add(nr);
                r = target.Count - 1;
            }
            else
            {
                var b = target[r][2] ?? "";
                target[r][2] = string.IsNullOrEmpty(b) ? sBatchNumber : b + "/" + sBatchNumber;
                target[r][3] = sDate;
            }
            var cur = 0.0;
            if (target[r].Count > 4 && target[r][4] != null)
                double.TryParse(target[r][4], NumberStyles.Any, CultureInfo.InvariantCulture, out cur);
            target[r][4] = (cur + yQty * qty).ToString(CultureInfo.InvariantCulture);
            if (target[r].Count < 6) { while (target[r].Count < 6) target[r].Add(null); }
            target[r][5] = remark;
        }
    }

    public async Task SortPlanAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        st.PipelineGrids[3].Clear();
        if (st.ProcId == ResourceTypeIds.Qzd)
        {
            foreach (var r2 in st.PipelineGrids[2])
            {
                if (r2.Count < 5) continue;
                if (!double.TryParse(r2[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var pq) || pq == 0)
                    continue;
                var row = ScheduleCols.CreateEmptyRow();
                ScheduleCols.Set(row, ScheduleCols.ItemId, r2[0]);
                ScheduleCols.Set(row, ScheduleCols.ItemNumber, r2[1]);
                ScheduleCols.Set(row, ScheduleCols.BatchNumber, r2[2]);
                ScheduleCols.Set(row, ScheduleCols.PlanQty, r2[4]);
                ScheduleCols.Set(row, ScheduleCols.HRemark12, r2.Count > 5 ? r2[5] : "");
                st.PipelineGrids[3].Add(row);
            }

            const string sql = """
                select * from sc_routinginfo where @d between CONVERT(varchar(10),HActiveDate,120) and CONVERT(varchar(10),HCloseDate,120)
                """;
            await using var cmd = new SqlCommand(sql, cn);
            cmd.Parameters.AddWithValue("@d", st.PipelineDateFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            await using var rr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            var routings = new List<Dictionary<string, string?>>();
            while (await rr.ReadAsync(ct).ConfigureAwait(false))
            {
                var d = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < rr.FieldCount; i++)
                    d[rr.GetName(i)] = rr.IsDBNull(i) ? null : Convert.ToString(rr.GetValue(i), CultureInfo.InvariantCulture);
                routings.Add(d);
            }

            foreach (var route in routings)
            {
                route.TryGetValue("HItemID", out var itemId);
                foreach (var row in st.PipelineGrids[3])
                {
                    if (ScheduleCols.Get(row, ScheduleCols.ItemId) != itemId) continue;
                    ScheduleCols.Set(row, ScheduleCols.ItemDxxh, Rg(route, "HDXXH"));
                    ScheduleCols.Set(row, ScheduleCols.ItemYs, Rg(route, "Hys"));
                    ScheduleCols.Set(row, ScheduleCols.ItemCd, Rg(route, "hcd"));
                    ScheduleCols.Set(row, ScheduleCols.ItemXj, Rg(route, "Hxj"));
                    ScheduleCols.Set(row, ScheduleCols.ItemDz1, Rg(route, "hdz1"));
                    ScheduleCols.Set(row, ScheduleCols.ItemDz2, Rg(route, "HDZ2"));
                    ScheduleCols.Set(row, ScheduleCols.ItemMfs1, Rg(route, "HMFSid1"));
                    ScheduleCols.Set(row, ScheduleCols.ItemMfs2, Rg(route, "HMFSid2"));
                    ScheduleCols.Set(row, ScheduleCols.ItemGx1, Rg(route, "HGX1"));
                    ScheduleCols.Set(row, ScheduleCols.ItemGx2, Rg(route, "HGX2"));
                    ScheduleCols.Set(row, ScheduleCols.RoutingId, Rg(route, "HInterID"));
                    ScheduleCols.Set(row, ScheduleCols.St, Rg(route, "hstandardtime"));
                }
            }
        }
        else
        {
            foreach (var r2 in st.PipelineGrids[2])
            {
                if (r2.Count < 5) continue;
                if (!double.TryParse(r2[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var pq) || pq == 0)
                    continue;
                var matId = r2[0];
                var sql = """
                    select m.*,t.Terminal_Number,t.Terminal_Name,h.Shrinkable_Number,h.Shrinkable_Name,s.Seal_Number,s.Seal_Name
                    from Sc_SpliceLineMain m
                    left join Terminals t on t.Terminal_Id = m.HTerminal_ID
                    left join Shrinkable h on m.HShrinkable_Id = h.Shrinkable_Id
                    left join Seals s on s.Seal_Id = m.HSeal_Id
                    where m.HMaterialID = @id AND @d between hactivedate and isnull(HLossDate, getdate()+1)
                    """;
                await using var cmd = new SqlCommand(sql, cn);
                cmd.Parameters.AddWithValue("@id", long.Parse(matId!, CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@d", st.PipelineDateFrom);
                await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    var row = ScheduleCols.CreateEmptyRow();
                    ScheduleCols.Set(row, ScheduleCols.ItemId, matId);
                    ScheduleCols.Set(row, ScheduleCols.ItemNumber, reader.GetStringLoose("HBillCode"));
                    ScheduleCols.Set(row, ScheduleCols.ItemName, reader.GetStringLoose("HDescribe"));
                    ScheduleCols.Set(row, ScheduleCols.BatchNumber, r2[2]);
                    ScheduleCols.Set(row, ScheduleCols.PlanQty, r2[4]);
                    ScheduleCols.Set(row, ScheduleCols.HRemark12, r2.Count > 5 ? r2[5] : "");
                    ScheduleCols.Set(row, ScheduleCols.ItemDz1, reader.GetStringLoose("Terminal_Number"));
                    ScheduleCols.Set(row, ScheduleCols.ItemMfs1, reader.GetStringLoose("Seal_Number"));
                    ScheduleCols.Set(row, ScheduleCols.RoutingId, reader.GetStringLoose("HInterID"));
                    st.PipelineGrids[3].Add(row);
                }
            }
        }

        ScheduleSortEngine.ClearDataForQzd(st.PipelineGrids[3]);
        ScheduleSortEngine.SortDataNew(st.PipelineGrids[3], st.ProcId, null);
        MoveMfsTop(st.PipelineGrids[3]);
        _session.Save(st);
    }

    private static string? Rg(IReadOnlyDictionary<string, string?> route, string key) =>
        route.TryGetValue(key, out var v) ? v : null;

    private static string? Dg(Dictionary<string, string?> d, string k) =>
        d.TryGetValue(k, out var v) ? v : null;

    private static void MoveMfsTop(List<List<string?>> grid)
    {
        var mfs = new List<List<string?>>();
        for (var i = grid.Count - 1; i >= 0; i--)
        {
            var m1 = ScheduleCols.Get(grid[i], ScheduleCols.ItemMfs1) ?? "";
            var m2 = ScheduleCols.Get(grid[i], ScheduleCols.ItemMfs2) ?? "";
            if (m1 == "" && m2 == "")
            {
                mfs.Add(ScheduleCols.CloneRow(grid[i]));
                grid.RemoveAt(i);
            }
        }
        for (var i = mfs.Count - 1; i >= 0; i--)
            grid.Add(mfs[i]);
    }

    private sealed class RoutingRow
    {
        public long WorkCenterId { get; set; }
        public long ResourceId { get; set; }
        public double HoursRemain { get; set; }
        public string D1 { get; set; } = "";
        public string D2 { get; set; } = "";
    }

    public async Task SetResourceAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        st.PipelineGrids[4].Clear();
        foreach (var r in st.PipelineGrids[3])
            st.PipelineGrids[4].Add(ScheduleCols.CloneRow(r));

        var dayCount = (int)(st.PipelineDateTo.Date - st.PipelineDateFrom.Date).TotalDays;
        if (dayCount < 0) dayCount = 0;
        for (var c = 0; c <= dayCount; c++)
        {
            var sDate = st.PipelineDateFrom.Date.AddDays(c);
            await RoutingSetAsync(cn, st.PipelineGrids[4], st.ProcId, sDate, ct).ConfigureAwait(false);
        }
        _session.Save(st);
    }

    private static async Task RoutingSetAsync(
        SqlConnection cn,
        List<List<string?>> ogrd,
        int procId,
        DateTime sDate,
        CancellationToken ct)
    {
        var routing = new List<RoutingRow>();
        var sqlCap = """
            select c.hitemid as HWorkCenterID,r.hresourceid,r.hhours as hworktimes
            from gy_workcenter c,gy_resourceableset r,gy_resource s
            where r.hyear=@y and r.hmonth=@m and r.hday=@d
              and s.hinterid=r.hresourceid and c.hitemid=s.hworkcenterid
              and s.HPositionID=@proc and s.HStopflag=0
            """;
        await using (var cmd = new SqlCommand(sqlCap, cn))
        {
            cmd.Parameters.AddWithValue("@y", sDate.Year);
            cmd.Parameters.AddWithValue("@m", sDate.Month);
            cmd.Parameters.AddWithValue("@d", sDate.Day);
            cmd.Parameters.AddWithValue("@proc", procId);
            await using var rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                routing.Add(new RoutingRow
                {
                    WorkCenterId = Convert.ToInt64(rdr.GetValue(0), CultureInfo.InvariantCulture),
                    ResourceId = Convert.ToInt64(rdr.GetValue(1), CultureInfo.InvariantCulture),
                    HoursRemain = Convert.ToDouble(rdr.GetValue(2), CultureInfo.InvariantCulture)
                });
            }
        }

        foreach (var row in ogrd)
        {
            var res = ScheduleCols.Get(row, ScheduleCols.Resource) ?? "";
            if (!string.IsNullOrEmpty(res)) continue;
            var itemId = ScheduleCols.Get(row, ScheduleCols.ItemId) ?? "";
            await using var cmdRt = new SqlCommand(
                "select * from rt_routing where hitemid=@id order by hno", cn);
            cmdRt.Parameters.AddWithValue("@id", itemId);
            await using var oRs = await cmdRt.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await oRs.ReadAsync(ct).ConfigureAwait(false))
            {
                var wc = Convert.ToInt64(oRs.GetValue(oRs.GetOrdinal("HWorkCenterID")), CultureInfo.InvariantCulture);
                var resId = Isable(row, routing, wc, procId);
                if (resId <= 0) continue;
                await using var cmdRes = new SqlCommand(
                    "select * from gy_resource where HStopflag=0 and hinterid=@id", cn);
                cmdRes.Parameters.AddWithValue("@id", resId);
                await using var rr = await cmdRes.ExecuteReaderAsync(ct).ConfigureAwait(false);
                if (!await rr.ReadAsync(ct).ConfigureAwait(false)) continue;
                ScheduleCols.Set(row, ScheduleCols.Resource, rr.GetStringLoose("HNumber"));
                ScheduleCols.Set(row, ScheduleCols.ResourceName, rr.GetStringLoose("HName"));
                ScheduleCols.Set(row, ScheduleCols.PlanDate, sDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                ScheduleCols.Set(row, ScheduleCols.SortId, Convert.ToString(oRs.GetValue(oRs.GetOrdinal("HNo")), CultureInfo.InvariantCulture));
                break;
            }
        }
    }

    private static long Isable(List<string?> row, List<RoutingRow> routing, long workCenterId, int procId)
    {
        foreach (var rr in routing)
        {
            if (rr.WorkCenterId != workCenterId) continue;
            var iHour = 0.0;
            var dz1 = ScheduleCols.Get(row, ScheduleCols.ItemDz1) ?? "";
            var dz2 = ScheduleCols.Get(row, ScheduleCols.ItemDz2) ?? "";
            if (!string.IsNullOrEmpty(dz1))
            {
                if (rr.D1 == "" && rr.D2 == "")
                {
                    iHour += 0.1666;
                    rr.D1 = dz1;
                }
                else if (dz1 != rr.D1 && dz1 != rr.D2)
                {
                    iHour += 0.1666;
                    rr.D1 = dz1;
                }
            }
            if (!string.IsNullOrEmpty(dz2))
            {
                if (dz2 != rr.D1 && dz2 != rr.D2)
                {
                    iHour += 0.1666;
                    rr.D2 = dz2;
                }
            }
            var stTime = 0.0;
            double.TryParse(ScheduleCols.Get(row, ScheduleCols.St), NumberStyles.Any, CultureInfo.InvariantCulture, out stTime);
            var pq = 0.0;
            double.TryParse(ScheduleCols.Get(row, ScheduleCols.PlanQty), NumberStyles.Any, CultureInfo.InvariantCulture, out pq);
            iHour += stTime * pq / 3600;
            ScheduleCols.Set(row, ScheduleCols.Hours, iHour.ToString(CultureInfo.InvariantCulture));
            rr.HoursRemain -= iHour;
            return rr.ResourceId;
        }
        return -1;
    }

    public Task SetShiftsAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        st.PipelineGrids[5].Clear();
        foreach (var r in st.PipelineGrids[4])
            st.PipelineGrids[5].Add(ScheduleCols.CloneRow(r));

        var dayCount = (int)(st.PipelineDateTo.Date - st.PipelineDateFrom.Date).TotalDays;
        if (dayCount < 0) dayCount = 0;
        var grid = st.PipelineGrids[5];
        for (var c = 0; c <= dayCount; c++)
        {
            var day = st.PipelineDateFrom.Date.AddDays(c);
            for (var r = 0; r < grid.Count; r++)
            {
                var pd = ScheduleCols.Get(grid[r], ScheduleCols.PlanDate);
                if (string.IsNullOrEmpty(pd) || !DateTime.TryParse(pd, out var pdd) || pdd.Date != day.Date)
                    continue;
                if (!string.IsNullOrEmpty(ScheduleCols.Get(grid[r], ScheduleCols.ShiftName)))
                    continue;
                var resCode = ScheduleCols.Get(grid[r], ScheduleCols.Resource) ?? "";
                double cSum = 0;
                for (var n = r; n < grid.Count; n++)
                {
                    var pd2 = ScheduleCols.Get(grid[n], ScheduleCols.PlanDate);
                    if (!DateTime.TryParse(pd2, out var pdd2) || pdd2.Date != day.Date) continue;
                    if ((ScheduleCols.Get(grid[n], ScheduleCols.Resource) ?? "") != resCode) continue;
                    double h = 0;
                    double.TryParse(ScheduleCols.Get(grid[n], ScheduleCols.Hours), NumberStyles.Any, CultureInfo.InvariantCulture, out h);
                    cSum += h;
                }
                if (cSum <= 0) continue;
                double cSum1 = 0;
                for (var n = r; n < grid.Count; n++)
                {
                    var pd2 = ScheduleCols.Get(grid[n], ScheduleCols.PlanDate);
                    if (!DateTime.TryParse(pd2, out var pdd2) || pdd2.Date != day.Date) continue;
                    if ((ScheduleCols.Get(grid[n], ScheduleCols.Resource) ?? "") != resCode) continue;
                    double h = 0;
                    double.TryParse(ScheduleCols.Get(grid[n], ScheduleCols.Hours), NumberStyles.Any, CultureInfo.InvariantCulture, out h);
                    cSum1 += h;
                    ScheduleCols.Set(grid[n], ScheduleCols.ShiftName, cSum1 > cSum / 2 ? "晚" : "早");
                }
            }
        }
        _session.Save(st);
        return Task.CompletedTask;
    }

    public Task FinalConfirmAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        st.PipelineGrids[0].Clear();
        foreach (var r in st.PipelineGrids[5])
            st.PipelineGrids[0].Add(ScheduleCols.CloneRow(r));
        _session.Save(st);
        return Task.CompletedTask;
    }

    public async Task RunFullPipelineAsync(CancellationToken ct = default)
    {
        await SplitNeedAsync(ct).ConfigureAwait(false);
        await SortPlanAsync(ct).ConfigureAwait(false);
        await SetResourceAsync(ct).ConfigureAwait(false);
        await SetShiftsAsync(ct).ConfigureAwait(false);
        await FinalConfirmAsync(ct).ConfigureAwait(false);
    }

    public async Task SaveDataAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        var grid = st.PipelineGrids[0];
        if (grid.Count == 0)
            throw new InvalidOperationException("当前界面无可确认计划");

        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);

        if (st.ProcId == ResourceTypeIds.Qzd)
        {
            await using (var chk = new SqlCommand(
                       "select count(1) from sc_processplanbill_mes where hdate between @f and @t", cn))
            {
                chk.Parameters.AddWithValue("@f", st.PipelineDateFrom.Date);
                chk.Parameters.AddWithValue("@t", st.PipelineDateTo.Date);
                var cnt = (int)(await chk.ExecuteScalarAsync(ct).ConfigureAwait(false) ?? 0);
                if (cnt > 0)
                    throw new InvalidOperationException("当天存在已完工计划，取消导入或确认后继续。");
            }
        }
        else
        {
            await using var chk = new SqlCommand(
                "select count(1) from Sc_SpliceLinePlanBill where hdate between @f and @t", cn);
            chk.Parameters.AddWithValue("@f", st.PipelineDateFrom.Date);
            chk.Parameters.AddWithValue("@t", st.PipelineDateTo.Date);
            var cnt = (int)(await chk.ExecuteScalarAsync(ct).ConfigureAwait(false) ?? 0);
            if (cnt > 0)
                throw new InvalidOperationException("当天存在已完工计划，取消导入或确认后继续。");
        }

        long tempResourceId = 0;
        if (!AllowSave(grid))
        {
            await using var findTemp = new SqlCommand("""
                select top 1 a.HInterID from gy_resource a
                join gy_workcenter b on a.hworkcenterid=b.hitemid
                where a.hnumber like '%99' and b.hdeptid=@dept and a.HPositionID=@proc
                """, cn);
            findTemp.Parameters.AddWithValue("@dept", st.DeptId);
            findTemp.Parameters.AddWithValue("@proc", st.ProcId);
            var o = await findTemp.ExecuteScalarAsync(ct).ConfigureAwait(false);
            if (o == null || o == DBNull.Value)
                throw new InvalidOperationException("存在未分配资源计划且临时机台未找到。");
            tempResourceId = Convert.ToInt64(o, CultureInfo.InvariantCulture);
        }

        foreach (var row in grid)
        {
            var res = ScheduleCols.Get(row, ScheduleCols.Resource) ?? "";
            if (st.ProcId == ResourceTypeIds.Qzd)
            {
                if (!string.IsNullOrEmpty(res))
                {
                    await InsertProcessPlanBillAsync(cn, row, st.PipelineDateFrom, useResourceNumber: true, res, 0, ct).ConfigureAwait(false);
                }
                else
                {
                    await InsertProcessPlanBillAsync(cn, row, st.PipelineDateFrom, useResourceNumber: false, "", tempResourceId, ct).ConfigureAwait(false);
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(res))
                {
                    await InsertSpliceLineAsync(cn, row, useNumber: true, res, 0, ct).ConfigureAwait(false);
                }
                else
                {
                    await InsertSpliceLineAsync(cn, row, useNumber: false, "", tempResourceId, ct).ConfigureAwait(false);
                }
            }
        }

        for (var i = 0; i < 6; i++)
            st.PipelineGrids[i].Clear();
        _session.Save(st);
    }

    private static bool AllowSave(List<List<string?>> grid)
    {
        foreach (var row in grid)
        {
            if (string.IsNullOrWhiteSpace(ScheduleCols.Get(row, ScheduleCols.Resource)))
                return false;
        }
        return true;
    }

    private static async Task InsertProcessPlanBillAsync(
        SqlConnection cn,
        List<string?> row,
        DateTime dtpDate,
        bool useResourceNumber,
        string resourceNumber,
        long tempResourceId,
        CancellationToken ct)
    {
        var sort = ScheduleCols.Get(row, ScheduleCols.SortId) ?? "0";
        var planDate = ScheduleCols.Get(row, ScheduleCols.PlanDate) ?? dtpDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var itemId = ScheduleCols.Get(row, ScheduleCols.ItemId) ?? "";
        var qty = ScheduleCols.Get(row, ScheduleCols.PlanQty) ?? "0";
        var hours = ScheduleCols.Get(row, ScheduleCols.Hours) ?? "0";
        var shift = ScheduleCols.Get(row, ScheduleCols.ShiftName) ?? "";
        var routing = ScheduleCols.Get(row, ScheduleCols.RoutingId) ?? "0";
        var gx1 = (ScheduleCols.Get(row, ScheduleCols.ItemGx1) ?? "").Replace("'", "''");
        var gx2 = (ScheduleCols.Get(row, ScheduleCols.ItemGx2) ?? "").Replace("'", "''");
        var batch = (ScheduleCols.Get(row, ScheduleCols.BatchNumber) ?? "").Replace("'", "''");
        var pinfan = (ScheduleCols.Get(row, ScheduleCols.HRemark12) ?? "").Replace("'", "''");
        var remarkDate = dtpDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var classId = shift.Contains("早") ? 1 : 2;

        var sql = useResourceNumber
            ? """
              insert into sc_ProcessPlanBill_MES(hResourceID,HNo,HDate,HItemID,hqty,Hstatus,HHours,HRemark,HShiftsID,HClassID,HRoutingID,HItemGX1,HItemGX2,HProductBatch,HProductNums)
              select r.hinterid,@sort,@pdate,@itemid,@qty,30,@hours,@hremark,14,@classid,@routing,@gx1,@gx2,@batch,@pinfan
              from gy_resource r
              left join (select * from sc_v_routinginfo where hitemid=@itemid) as a on 1=1
              where r.hnumber=@rnum
              """
            : """
              insert into sc_ProcessPlanBill_MES(hResourceID,HNo,HDate,HItemID,hqty,Hstatus,HHours,HRemark,HShiftsID,HClassID,HRoutingID,HItemGX1,HItemGX2,HProductBatch,HProductNums)
              select r.hinterid,@sort,convert(date, getdate()),@itemid,@qty,30,@hours,@hremark,14,@classid,@routing,@gx1,@gx2,@batch,@pinfan
              from gy_resource r
              left join (select * from sc_v_routinginfo where hitemid=@itemid) as a on 1=1
              where r.hinterid=@rid
              """;
        await using var cmd = new SqlCommand(sql, cn);
        cmd.Parameters.AddWithValue("@sort", int.Parse(sort, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@pdate", DateTime.Parse(planDate, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@itemid", itemId);
        cmd.Parameters.AddWithValue("@qty", decimal.Parse(qty, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@hours", double.Parse(hours, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@hremark", $"{remarkDate} {shift}");
        cmd.Parameters.AddWithValue("@classid", classId);
        cmd.Parameters.AddWithValue("@routing", long.Parse(routing, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@gx1", gx1);
        cmd.Parameters.AddWithValue("@gx2", gx2);
        cmd.Parameters.AddWithValue("@batch", batch);
        cmd.Parameters.AddWithValue("@pinfan", pinfan);
        if (useResourceNumber)
            cmd.Parameters.AddWithValue("@rnum", resourceNumber);
        else
            cmd.Parameters.AddWithValue("@rid", tempResourceId);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task InsertSpliceLineAsync(
        SqlConnection cn,
        List<string?> row,
        bool useNumber,
        string resourceNumber,
        long tempResourceId,
        CancellationToken ct)
    {
        var planDate = ScheduleCols.Get(row, ScheduleCols.PlanDate) ?? "";
        var qty = ScheduleCols.Get(row, ScheduleCols.PlanQty) ?? "0";
        var batch = (ScheduleCols.Get(row, ScheduleCols.BatchNumber) ?? "").Replace("'", "''");
        var routing = ScheduleCols.Get(row, ScheduleCols.RoutingId) ?? "0";
        var sql = useNumber
            ? """
              insert into Sc_SpliceLinePlanBill(HResourceID,HDate,HSpliceLineMainID,HSpliceLineDescribe,HQty,HRemark,HStatus,HReportQty,HMaker,HMakeDate,HProductBatch)
              select (select HInterID from gy_resource where hnumber=@rnum),@pdate,HInterID,HDescribe,@qty,'',30,0,'',GETDATE(),@batch
              from Sc_SpliceLineMain where HInterID=@route
              """
            : """
              insert into Sc_SpliceLinePlanBill(HResourceID,HDate,HSpliceLineMainID,HSpliceLineDescribe,HQty,HRemark,HStatus,HReportQty,HMaker,HMakeDate,HProductBatch)
              select @rid,@pdate,HInterID,HDescribe,@qty,'',30,0,'',GETDATE(),@batch
              from Sc_SpliceLineMain where HInterID=@route
              """;
        await using var cmd = new SqlCommand(sql, cn);
        cmd.Parameters.AddWithValue("@pdate", DateTime.Parse(planDate, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@qty", decimal.Parse(qty, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@batch", batch);
        cmd.Parameters.AddWithValue("@route", long.Parse(routing, CultureInfo.InvariantCulture));
        if (useNumber)
            cmd.Parameters.AddWithValue("@rnum", resourceNumber);
        else
            cmd.Parameters.AddWithValue("@rid", tempResourceId);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task ReSortDbAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        if (st.ProcId != ResourceTypeIds.Qzd) return;
        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        foreach (var row in st.DbGrid)
        {
            var sort = ScheduleCols.Get(row, ScheduleCols.SortId) ?? "0";
            var id = ScheduleCols.Get(row, ScheduleCols.InterId) ?? "0";
            await using var cmd = new SqlCommand(
                "update sc_processplanbill_mes set hno=@s where hinterid=@id", cn);
            cmd.Parameters.AddWithValue("@s", int.Parse(sort, CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("@id", long.Parse(id, CultureInfo.InvariantCulture));
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        _session.Save(st);
    }

    public async Task LoadDbGridAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        var f = st.DbFilter;
        var sql = """
            select a.* from sc_v_processplanbill_mes a where 1=1
            and 日期=@d
            """;
        if (f.ClassIndex >= 0)
            sql += " and 班次=@bc ";
        sql += " and 生产资源编码 like @jt ";
        sql += " and (密封塞1 like @seal or 密封塞2 like @seal) ";
        sql += " and (端子1 like @ter or 端子2 like @ter) ";
        sql += " and 长度 between @l1 and @l2 ";
        sql += " and convert(decimal(18,6),线径) between @x1 and @x2 ";
        sql += " and 状态 in (30,32) ";
        if (f.ChkAuto == 1)
            sql += " and (工序1<>'自动' and 工序2<>'自动') ";
        if (f.ChkManual == 0)
            sql += " and (工序1<>'手动' or 工序2<>'手动') ";
        if (!string.IsNullOrEmpty(f.Color))
            sql += " and 颜色=@color ";
        if (!string.IsNullOrEmpty(f.LineType))
            sql += " and 电线型号=@lt ";

        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand(sql, cn) { CommandTimeout = 300 };
        cmd.Parameters.AddWithValue("@d", st.DbGridDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (f.ClassIndex >= 0)
            cmd.Parameters.AddWithValue("@bc", f.ClassIndex + 1);
        cmd.Parameters.AddWithValue("@jt", $"%{f.Machine}%");
        cmd.Parameters.AddWithValue("@seal", $"%{f.Seal}%");
        cmd.Parameters.AddWithValue("@ter", $"%{f.Terminal}%");
        cmd.Parameters.AddWithValue("@l1", f.LineLenFrom);
        cmd.Parameters.AddWithValue("@l2", f.LineLenTo);
        cmd.Parameters.AddWithValue("@x1", f.LineSizeFrom);
        cmd.Parameters.AddWithValue("@x2", f.LineSizeTo);
        if (!string.IsNullOrEmpty(f.Color))
            cmd.Parameters.AddWithValue("@color", f.Color);
        if (!string.IsNullOrEmpty(f.LineType))
            cmd.Parameters.AddWithValue("@lt", f.LineType);

        st.DbGrid.Clear();
        await using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
        {
            var row = ScheduleCols.CreateEmptyRow();
            ScheduleCols.Set(row, ScheduleCols.Resource, r.GetStringLoose("生产资源编码"));
            ScheduleCols.Set(row, ScheduleCols.ResourceName, r.GetStringLoose("生产资源"));
            ScheduleCols.Set(row, ScheduleCols.ShiftName, r.GetStringLoose("班次"));
            ScheduleCols.Set(row, ScheduleCols.SortId, r.GetStringLoose("序号"));
            ScheduleCols.Set(row, ScheduleCols.ItemId, r.GetStringLoose("产品id"));
            ScheduleCols.Set(row, ScheduleCols.ItemNumber, r.GetStringLoose("产品编码"));
            ScheduleCols.Set(row, ScheduleCols.ItemName, r.GetStringLoose("名称"));
            ScheduleCols.Set(row, ScheduleCols.ItemDxxh, r.GetStringLoose("电线型号"));
            ScheduleCols.Set(row, ScheduleCols.ItemYs, r.GetStringLoose("颜色"));
            ScheduleCols.Set(row, ScheduleCols.ItemCd, r.GetStringLoose("长度"));
            ScheduleCols.Set(row, ScheduleCols.ItemXj, r.GetStringLoose("线径"));
            ScheduleCols.Set(row, ScheduleCols.ItemDz1, r.GetStringLoose("端子1"));
            ScheduleCols.Set(row, ScheduleCols.ItemDz2, r.GetStringLoose("端子2"));
            ScheduleCols.Set(row, ScheduleCols.ItemMfs1, r.GetStringLoose("密封塞1"));
            ScheduleCols.Set(row, ScheduleCols.ItemMfs2, r.GetStringLoose("密封塞2"));
            ScheduleCols.Set(row, ScheduleCols.ItemGx1, r.GetStringLoose("工序1"));
            ScheduleCols.Set(row, ScheduleCols.ItemGx2, r.GetStringLoose("工序2"));
            ScheduleCols.Set(row, ScheduleCols.PlanQty, r.GetStringLoose("数量"));
            ScheduleCols.Set(row, ScheduleCols.RoutingId, r.GetStringLoose("工艺流ID"));
            ScheduleCols.Set(row, ScheduleCols.InterId, r.GetStringLoose("ID"));
            st.DbGrid.Add(row);
        }
        _session.Save(st);
    }

    public async Task LoadDbGridManualAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        var f = st.DbFilter;
        var sql = """
            select * from sc_v_processplanbill_mes_manual a,
            (select distinct htopbomitem from gy_item_byd) as b
            where 1=1 and 日期=@d
            """;
        if (f.ClassIndex >= 0)
            sql += " and 班次=@bc ";
        sql += " and 生产资源编码 like @jt ";
        sql += " and 密封塞 like @seal ";
        sql += " and 端子 like @ter ";
        sql += " and 长度 between @l1 and @l2 ";
        sql += " and convert(decimal(18,6),线径) between @x1 and @x2 ";
        sql += " and convert(decimal(18,6),剥线长度1) between @b1 and @b2 ";
        sql += " and convert(decimal(18,6),剥线长度2) between @b1 and @b2 ";
        sql += " and 状态=30 and a.产品编码 like b.htopbomitem + '[_]%' ";

        if (!string.IsNullOrEmpty(f.Color))
            sql += " and 颜色=@color ";
        if (!string.IsNullOrEmpty(f.LineType))
            sql += " and 电线型号=@lt ";

        if (!string.IsNullOrEmpty(f.ItemTypeFilter))
        {
            var parts = f.ItemTypeFilter.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var conds = new List<string>();
            foreach (var p in parts)
            {
                var ch = p.Length > 0 ? char.ToUpperInvariant(p[0]) : ' ';
                conds.Add(ch switch
                {
                    'Y' => "isnull(b.htype,0)=1",
                    'F' => "isnull(b.htype,0)=2",
                    'D' => "isnull(b.htype,0)=3",
                    'Q' => "isnull(b.htype,0)=4",
                    'E' => "isnull(b.htype,0)=5",
                    _ => "1=0"
                });
            }
            if (conds.Count > 0)
                sql += " and (" + string.Join(" or ", conds) + ") ";
        }

        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = new SqlCommand(sql, cn) { CommandTimeout = 300 };
        cmd.Parameters.AddWithValue("@d", st.DbGridDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (f.ClassIndex >= 0)
            cmd.Parameters.AddWithValue("@bc", f.ClassIndex + 1);
        cmd.Parameters.AddWithValue("@jt", $"%{f.Machine}%");
        cmd.Parameters.AddWithValue("@seal", $"%{f.Seal}%");
        cmd.Parameters.AddWithValue("@ter", $"%{f.Terminal}%");
        cmd.Parameters.AddWithValue("@l1", f.LineLenFrom);
        cmd.Parameters.AddWithValue("@l2", f.LineLenTo);
        cmd.Parameters.AddWithValue("@x1", f.LineSizeFrom);
        cmd.Parameters.AddWithValue("@x2", f.LineSizeTo);
        cmd.Parameters.AddWithValue("@b1", f.BtFrom);
        cmd.Parameters.AddWithValue("@b2", f.BtTo);
        if (!string.IsNullOrEmpty(f.Color))
            cmd.Parameters.AddWithValue("@color", f.Color);
        if (!string.IsNullOrEmpty(f.LineType))
            cmd.Parameters.AddWithValue("@lt", f.LineType);

        st.DbGrid.Clear();
        await using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
        {
            var row = ScheduleCols.CreateEmptyRow();
            ScheduleCols.Set(row, ScheduleCols.Resource, r.GetStringLoose("生产资源编码"));
            ScheduleCols.Set(row, ScheduleCols.ResourceName, r.GetStringLoose("生产资源"));
            ScheduleCols.Set(row, ScheduleCols.ShiftName, r.GetStringLoose("班次"));
            ScheduleCols.Set(row, ScheduleCols.SortId, r.GetStringLoose("序号"));
            ScheduleCols.Set(row, ScheduleCols.ItemId, r.GetStringLoose("产品id"));
            ScheduleCols.Set(row, ScheduleCols.ItemNumber, r.GetStringLoose("产品编码"));
            ScheduleCols.Set(row, ScheduleCols.ItemName, r.GetStringLoose("名称"));
            ScheduleCols.Set(row, ScheduleCols.ItemDxxh, r.GetStringLoose("电线物料号"));
            ScheduleCols.Set(row, ScheduleCols.ItemYs, r.GetStringLoose("颜色"));
            ScheduleCols.Set(row, ScheduleCols.ItemCd, r.GetStringLoose("长度"));
            ScheduleCols.Set(row, ScheduleCols.ItemXj, r.GetStringLoose("线径"));
            ScheduleCols.Set(row, ScheduleCols.ItemDz1, r.GetStringLoose("端子"));
            ScheduleCols.Set(row, ScheduleCols.ItemMfs1, r.GetStringLoose("密封塞"));
            ScheduleCols.Set(row, ScheduleCols.PlanQty, r.GetStringLoose("数量"));
            ScheduleCols.Set(row, ScheduleCols.InterId, r.GetStringLoose("ID"));
            st.DbGrid.Add(row);
        }

        await using (var req = new SqlCommand("select * from Gy_RequireTerminal", cn))
        await using (var rr = await req.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            var required = new List<string>();
            while (await rr.ReadAsync(ct).ConfigureAwait(false))
            {
                var num = rr.GetStringLoose("HItemNumber");
                if (!string.IsNullOrEmpty(num)) required.Add(num);
            }
            foreach (var row in st.DbGrid)
            {
                var d1 = ScheduleCols.Get(row, ScheduleCols.ItemDz1);
                var d2 = ScheduleCols.Get(row, ScheduleCols.ItemDz2);
                if (required.Contains(d1 ?? "")) { }
                if (required.Contains(d2 ?? "")) { }
            }
        }
        _session.Save(st);
    }

    public async Task RefreshGraphicAsync(CancellationToken ct = default)
    {
        var st = _session.Get();
        var grid0 = st.PipelineGrids[0];
        st.GraphicData.Clear();
        st.GraphicMatrix.Clear();

        foreach (var row in grid0)
        {
            var res = ScheduleCols.Get(row, ScheduleCols.Resource) ?? "";
            var dt = ScheduleCols.Get(row, ScheduleCols.PlanDate) ?? "";
            var used = 0.0;
            double.TryParse(ScheduleCols.Get(row, ScheduleCols.Hours), NumberStyles.Any, CultureInfo.InvariantCulture, out used);
            var key = dt + "|" + res;
            var found = st.GraphicData.FindIndex(d => Dg(d, "key") == key);
            if (found < 0)
            {
                st.GraphicData.Add(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["key"] = key,
                    ["resource"] = res,
                    ["name"] = ScheduleCols.Get(row, ScheduleCols.ResourceName),
                    ["date"] = dt,
                    ["used"] = used.ToString(CultureInfo.InvariantCulture),
                    ["sum"] = "0",
                    ["avail"] = "0"
                });
            }
            else
            {
                var u = double.Parse(st.GraphicData[found]["used"] ?? "0", CultureInfo.InvariantCulture);
                st.GraphicData[found]["used"] = (u + used).ToString(CultureInfo.InvariantCulture);
            }
        }

        await using var cn = _db.CreateConnection();
        await cn.OpenAsync(ct).ConfigureAwait(false);
        var dayCount = (int)(st.PipelineDateTo.Date - st.PipelineDateFrom.Date).TotalDays;
        if (dayCount < 0) dayCount = 0;
        for (var c = 0; c <= dayCount; c++)
        {
            var sDate = st.PipelineDateFrom.Date.AddDays(c);
            await using var cmd = new SqlCommand("""
                select s.hnumber,r.hhours as hworktimes
                from gy_resourceableset r,gy_resource s
                where r.hyear=@y and r.hmonth=@m and r.hday=@day
                  and s.hinterid=r.hresourceid and s.HPositionID=10 and s.HStopflag=0
                """, cn);
            cmd.Parameters.AddWithValue("@y", sDate.Year);
            cmd.Parameters.AddWithValue("@m", sDate.Month);
            cmd.Parameters.AddWithValue("@day", sDate.Day);
            await using var rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                var num = Convert.ToString(rdr.GetValue(0), CultureInfo.InvariantCulture);
                var cap = Convert.ToDouble(rdr.GetValue(1), CultureInfo.InvariantCulture);
                foreach (var d in st.GraphicData)
                {
                    if (Dg(d, "date") == sDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        && Dg(d, "resource") == num)
                    {
                        var used = double.Parse(d["used"] ?? "0", CultureInfo.InvariantCulture);
                        d["sum"] = cap.ToString(CultureInfo.InvariantCulture);
                        d["avail"] = (cap - used).ToString(CultureInfo.InvariantCulture);
                    }
                }
            }
        }

        var dates = new List<string>();
        for (var c = 0; c <= dayCount; c++)
            dates.Add(st.PipelineDateFrom.Date.AddDays(c).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var resList = st.GraphicData.Select(d => Dg(d, "resource") ?? "").Distinct().ToList();
        var header = new List<string?> { "资源编码" };
        header.AddRange(dates);
        st.GraphicMatrix.Add(header);
        foreach (var resCode in resList)
        {
            if (string.IsNullOrEmpty(resCode)) continue;
            var line = new List<string?> { resCode };
            foreach (var dt in dates)
            {
                var g = st.GraphicData.Find(x =>
                    Dg(x, "resource") == resCode && Dg(x, "date") == dt);
                if (g == null)
                {
                    line.Add("");
                }
                else
                {
                    var u = Dg(g, "used") ?? "0";
                    var s = Dg(g, "sum") ?? "0";
                    line.Add($"{u}/{s}");
                }
            }
            st.GraphicMatrix.Add(line);
        }
        _session.Save(st);
    }

    public string BuildChartBoardUrl(int reportKey, DateTime d, int resourceListIndex, long deptId)
    {
        var baseUrl = _opt.ChartBoardBaseUrl.TrimEnd('/');
        return $"{baseUrl}?Procedure=P_Sc_ReportNow&Procedure1={reportKey}&Procedure2={d:yyyy-MM-dd}&Procedure3=&Procedure4={resourceListIndex}&Procedure5={deptId}";
    }
}
