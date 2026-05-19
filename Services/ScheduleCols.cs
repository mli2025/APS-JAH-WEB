namespace WAES.PCYH.Web.Services;

/// <summary>Column indices aligned with VB6 Sc_ScheduleConfirm / frmChange LoadUI.</summary>
public static class ScheduleCols
{
    public const int Count = 31;

    public const int Resource = 0;
    public const int ResourceName = 1;
    public const int ShiftName = 2;
    public const int SortId = 3;
    public const int TaskBillNo = 4;
    public const int ItemId = 5;
    public const int ItemNumber = 6;
    public const int ItemName = 7;
    public const int ItemDxxh = 8;
    public const int ItemXj = 9;
    public const int ItemYs = 10;
    public const int ItemCd = 11;
    public const int ItemDz1 = 12;
    public const int ItemDz2 = 13;
    public const int ItemMfs1 = 14;
    public const int ItemMfs2 = 15;
    public const int ItemGx1 = 16;
    public const int ItemGx2 = 17;
    public const int PlanQty = 18;
    public const int St = 19;
    public const int Hours = 20;
    public const int BomId = 21;
    public const int RoutingId = 22;
    public const int InterId = 23;
    public const int Count1 = 24;
    public const int Count2 = 25;
    public const int Point = 26;
    public const int PointDetail = 27;
    public const int PlanDate = 28;
    public const int BatchNumber = 29;
    public const int HRemark12 = 30;

    public static string? Get(IReadOnlyList<string?> row, int col) =>
        col < row.Count ? row[col] : null;

    public static void Set(IList<string?> row, int col, string? value)
    {
        while (row.Count <= col)
            row.Add(null);
        row[col] = value;
    }

    public static List<string?> CreateEmptyRow()
    {
        var list = new List<string?>(Enumerable.Repeat<string?>(null, Count));
        return list;
    }

    public static List<string?> CloneRow(IReadOnlyList<string?> row)
    {
        var n = CreateEmptyRow();
        for (var i = 0; i < Math.Min(row.Count, Count); i++)
            n[i] = row[i];
        return n;
    }

    public static string[] HeadersPipeline() =>
    [
        "资源编码", "资源", "班次", "顺序号", "任务单号", "支路ID", "支路编码", "支路名称", "电线型号", "线径", "线色", "长度",
        "端子1", "端子2", "密封塞1", "密封塞2", "工序1", "工序2", "数量", "标准工时", "工时", "BOM", "工艺流ID", "内部ID", "C1", "C2", "Point", "Point Detail", "计划日期", "批次", "品番"
    ];

    public static string[] HeadersDbGrid() =>
    [
        "资源编码", "资源", "班次", "顺序号", "任务单号", "物料名称", "物料编码", "规格型号", "电线型号", "线径", "线色", "长度",
        "端子1", "端子2", "密封塞1", "密封塞2", "工序1", "工序2", "数量", "标准工时", "工时", "BOM", "工艺流ID", "内部ID", "C1", "C2", "Point", "Point Detail", "计划日期", "批次", "品番"
    ];
}
