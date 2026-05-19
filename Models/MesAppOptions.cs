namespace WAES.PCYH.Web.Models;

public class MesAppOptions
{
    public const string SectionName = "Mes";

    /// <summary>ChartBoard.html base URL (VB: WebBrowser Navigate).</summary>
    public string ChartBoardBaseUrl { get; set; } = "http://192.101.11.179:8086/ChartBoard.html";

    /// <summary>Optional SQL login override (VB used second arg to Connection.Open).</summary>
    public string? SqlUser { get; set; }

    public string? SqlPassword { get; set; }
}
