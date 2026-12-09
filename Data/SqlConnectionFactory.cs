using Microsoft.Data.SqlClient;

namespace AdoDataService.Data;

public interface ISqlConnectionFactory
{
    /// <summary>Creates and opens a new connection. Caller disposes it (ADO.NET pools the physical connection).</summary>
    Task<SqlConnection> OpenAsync(CancellationToken ct = default);

    /// <summary>Creates an unopened connection (used by SqlDataAdapter, which opens/closes automatically).</summary>
    SqlConnection Create();
}

public class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing connection string 'DefaultConnection'.");
    }

    public SqlConnection Create() => new(_connectionString);

    public async Task<SqlConnection> OpenAsync(CancellationToken ct = default)
    {
        var conn = Create();
        await conn.OpenAsync(ct);
        return conn;
    }
}
