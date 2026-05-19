using Microsoft.Data.SqlClient;

namespace WAES.PCYH.Web.Services;

public static class SqlReaderExtensions
{
    public static string? GetStringLoose(this SqlDataReader r, params string[] names)
    {
        foreach (var n in names)
        {
            try
            {
                var ord = r.GetOrdinal(n);
                return r.IsDBNull(ord) ? null : Convert.ToString(r.GetValue(ord));
            }
            catch (Exception)
            {
                return null;
            }
        }
        return null;
    }

    public static object? GetValueLoose(this SqlDataReader r, params string[] names)
    {
        foreach (var n in names)
        {
            try
            {
                var ord = r.GetOrdinal(n);
                return r.IsDBNull(ord) ? null : r.GetValue(ord);
            }
            catch (Exception)
            {
                return null;
            }
        }
        return null;
    }
}
