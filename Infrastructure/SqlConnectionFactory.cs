using Microsoft.Data.SqlClient;

namespace WAES.PCYH.Web.Infrastructure;

/// <summary>
/// 从配置创建 SQL Server 连接，供后续仓储/服务注入使用。
/// </summary>
public sealed class SqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
    }

    public SqlConnection CreateConnection()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection before using the database.");
        return new SqlConnection(_connectionString);
    }
}
