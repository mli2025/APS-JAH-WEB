namespace WAES.PCYH.Web.Services;

/// <summary>Ports VB SortData_New / CopyCountData / ClearData / ChangeRow.</summary>
public static class ScheduleSortEngine
{
    public static void ClearDataForQzd(List<List<string?>> rows)
    {
        foreach (var row in rows)
        {
            if (!string.Equals(ScheduleCols.Get(row, ScheduleCols.ItemGx1), "自动", StringComparison.Ordinal))
            {
                ScheduleCols.Set(row, ScheduleCols.ItemDz1, "");
                ScheduleCols.Set(row, ScheduleCols.ItemMfs1, "");
            }
            if (!string.Equals(ScheduleCols.Get(row, ScheduleCols.ItemGx2), "自动", StringComparison.Ordinal))
            {
                ScheduleCols.Set(row, ScheduleCols.ItemDz2, "");
                ScheduleCols.Set(row, ScheduleCols.ItemMfs2, "");
            }
        }
    }

    public static void ChangeRow(List<List<string?>> list, int r, int r1)
    {
        if (r == r1) return;
        var tmp = ScheduleCols.CloneRow(list[r]);
        var max = Math.Max(list[r].Count, list[r1].Count);
        for (var c = 0; c < max; c++)
        {
            var v = c < list[r1].Count ? list[r1][c] : null;
            ScheduleCols.Set(list[r], c, v);
        }
        for (var c = 0; c < ScheduleCols.Count; c++)
            ScheduleCols.Set(list[r1], c, c < tmp.Count ? tmp[c] : null);
    }

    public static void SortDataNew(List<List<string?>> rows, int procId, Action<string>? setStatus = null)
    {
        if (procId == ResourceTypeIds.Qzd)
            ClearDataForQzd(rows);

        for (var r = 0; r < rows.Count; r++)
        {
            setStatus?.Invoke($"开始排序 {r + 1} / {rows.Count}");
            var n = CopyCountData(rows, r);
            if (n > r + 1 && n < rows.Count)
                ChangeRow(rows, r + 1, n);
        }
    }

    private static int AddTerm(string? _) => 0;

    private static int CopyCountData(List<List<string?>> ogrd, int row)
    {
        var sDxxh = ScheduleCols.Get(ogrd[row], ScheduleCols.ItemDxxh) ?? "";
        var sXj = ScheduleCols.Get(ogrd[row], ScheduleCols.ItemXj) ?? "";
        var sDz1 = ScheduleCols.Get(ogrd[row], ScheduleCols.ItemDz1) ?? "";
        var sMfs1 = ScheduleCols.Get(ogrd[row], ScheduleCols.ItemMfs1) ?? "";
        var sDz2 = ScheduleCols.Get(ogrd[row], ScheduleCols.ItemDz2) ?? "";
        var sMfs2 = ScheduleCols.Get(ogrd[row], ScheduleCols.ItemMfs2) ?? "";

        var compare = new List<string?[]>();
        for (var r = row + 1; r < ogrd.Count; r++)
        {
            compare.Add(new string?[9]);
            var nr = compare[^1];
            nr[0] = ScheduleCols.Get(ogrd[r], ScheduleCols.ItemDxxh);
            nr[1] = ScheduleCols.Get(ogrd[r], ScheduleCols.ItemXj);
            nr[2] = ScheduleCols.Get(ogrd[r], ScheduleCols.ItemDz1);
            nr[3] = ScheduleCols.Get(ogrd[r], ScheduleCols.ItemMfs1);
            nr[4] = ScheduleCols.Get(ogrd[r], ScheduleCols.ItemDz2);
            nr[5] = ScheduleCols.Get(ogrd[r], ScheduleCols.ItemMfs2);
            nr[6] = "0";
            nr[7] = r.ToString();
            nr[8] = "";
        }

        for (var i = 0; i < compare.Count; i++)
        {
            var cr = compare[i];
            double score = 0;
            var detail = "";
            if (sDxxh == cr[0]) { score += 3; detail += " 电线3 "; }
            if (sXj == cr[1]) { score += 10; detail += " 线径10 "; }

            void scoreDz(string? sDz, string labelPrefix)
            {
                if (string.IsNullOrWhiteSpace(sDz)) return;
                if (sDz == cr[2])
                {
                    score += 1000 + AddTerm(sDz);
                    detail += $" {labelPrefix}1000 ";
                    cr[2] = "";
                }
                else if (sDz == cr[4])
                {
                    score += 1000 + AddTerm(sDz);
                    detail += $" {labelPrefix}1000 ";
                    cr[4] = "";
                }
            }
            scoreDz(sDz1, "左端子");
            scoreDz(sDz2, "右端子");

            if (string.IsNullOrEmpty(cr[2])) { score += 1; detail += " 左端子空1 "; }
            if (string.IsNullOrEmpty(cr[4])) { score += 1; detail += " 右端子空1 "; }

            void scoreMfs(string? sMfs, string lab)
            {
                if (string.IsNullOrWhiteSpace(sMfs)) return;
                if (sMfs == cr[3]) { score += 10000; detail += $" {lab}10000 "; cr[3] = ""; }
                else if (sMfs == cr[5]) { score += 10000; detail += $" {lab}10000 "; cr[5] = ""; }
            }
            scoreMfs(sMfs1, "左密封塞");
            scoreMfs(sMfs2, "右密封塞");

            if (string.IsNullOrEmpty(cr[3])) { score += 3000; detail += " 左密封塞空3000 "; }
            if (string.IsNullOrEmpty(cr[5])) { score += 3000; detail += " 右密封塞空3000 "; }

            cr[6] = score.ToString(System.Globalization.CultureInfo.InvariantCulture);
            cr[8] = detail;
        }

        if (compare.Count == 0) return -1;

        for (var i = 1; i < compare.Count; i++)
        {
            var top = double.Parse(compare[0][6] ?? "0", System.Globalization.CultureInfo.InvariantCulture);
            var cur = double.Parse(compare[i][6] ?? "0", System.Globalization.CultureInfo.InvariantCulture);
            if (cur > top)
            {
                (compare[0], compare[i]) = (compare[i], compare[0]);
            }
        }

        var bestRow = int.Parse(compare[0][7] ?? "-1");
        if (bestRow >= 0 && bestRow < ogrd.Count)
        {
            ScheduleCols.Set(ogrd[bestRow], ScheduleCols.Point, compare[0][6]);
            ScheduleCols.Set(ogrd[bestRow], ScheduleCols.PointDetail, compare[0][8]);
        }
        return bestRow;
    }
}
