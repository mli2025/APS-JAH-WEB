using System.Globalization;
using Microsoft.Data.SqlClient;

namespace WAES.PCYH.Web.Services;

public static class SqlReaderExtensions
{
    public static long GetInt64Loose(this SqlDataReader r, int ordinal) =>
        r.IsDBNull(ordinal) ? 0 : Convert.ToInt64(r.GetValue(ordinal), CultureInfo.InvariantCulture);

    public static long? GetInt64LooseNullable(this SqlDataReader r, int ordinal) =>
        r.IsDBNull(ordinal) ? null : Convert.ToInt64(r.GetValue(ordinal), CultureInfo.InvariantCulture);

    public static int GetInt32Loose(this SqlDataReader r, int ordinal) =>
        r.IsDBNull(ordinal) ? 0 : Convert.ToInt32(r.GetValue(ordinal), CultureInfo.InvariantCulture);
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
