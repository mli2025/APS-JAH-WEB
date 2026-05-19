namespace WAES.PCYH.Web.Models;

/// <summary>Per-user session state mirroring VB6 in-memory grids.</summary>
public class ScheduleSessionState
{
    public int ProcId { get; set; }
    public long DeptId { get; set; }
    public double Dzx { get; set; }

    public DateTime PipelineDateFrom { get; set; } = DateTime.Today;
    public DateTime PipelineDateTo { get; set; } = DateTime.Today.AddDays(7);

    public DateTime DbGridDate { get; set; } = DateTime.Today;

    public DbGridFilterState DbFilter { get; set; } = new();

    /// <summary>grd(0)..grd(5) — each inner list length 31 when filled.</summary>
    public List<List<string?>>[] PipelineGrids { get; set; } = Enumerable.Range(0, 6)
        .Select(_ => new List<List<string?>>()).ToArray();

    /// <summary>已确认任务调整 — grdmain_DB.</summary>
    public List<List<string?>> DbGrid { get; set; } = new();

    public List<Dictionary<string, string?>> GraphicData { get; set; } = new();

    /// <summary>产能矩阵：列0资源编码，列1..n为 yyyy-MM-dd 用量/产能 文本。</summary>
    public List<List<string?>> GraphicMatrix { get; set; } = new();
}

public class DbGridFilterState
{
    public int ClassIndex { get; set; } = -1;
    public string Machine { get; set; } = "";
    public string Seal { get; set; } = "";
    public string Terminal { get; set; } = "";
    public decimal LineLenFrom { get; set; }
    public decimal LineLenTo { get; set; } = 999999;
    public decimal LineSizeFrom { get; set; }
    public decimal LineSizeTo { get; set; } = 999999;
    public int ChkAuto { get; set; }
    public int ChkManual { get; set; }
    public string Color { get; set; } = "";
    public string LineType { get; set; } = "";
    public string ItemTypeFilter { get; set; } = "";
    public decimal BtFrom { get; set; }
    public decimal BtTo { get; set; } = 999999;
    public bool UseManualView { get; set; }
}
