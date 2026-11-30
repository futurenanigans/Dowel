using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dowel.Tests;

// The database one runtime test class instance runs on. It is SQLite in memory unless the DOWEL_TEST_SQLSERVER
// environment variable holds a SQL Server connection string; then each instance gets a database of its own on that
// server and drops it when disposed. An in-memory SQLite database lives as long as its first open connection, so one
// connection is opened here and handed to every context.
internal sealed class TestDatabase : IDisposable
{
    public const string SqlServerVariable = "DOWEL_TEST_SQLSERVER";

    private const string InMemory = "DataSource=:memory:";

    private readonly SqliteConnection? _sqlite;
    private readonly SqlConnectionStringBuilder? _sqlServer;

    private TestDatabase(string? server)
    {
        if (string.IsNullOrWhiteSpace(server))
        {
            _sqlite = new SqliteConnection(InMemory);
            _sqlite.Open();
            return;
        }

        _sqlServer = new SqlConnectionStringBuilder(server) { InitialCatalog = $"Dowel_{Guid.NewGuid():N}" };
    }

    public bool IsSqlServer => _sqlServer is not null;

    public static TestDatabase Open()
    {
        return new TestDatabase(Environment.GetEnvironmentVariable(SqlServerVariable));
    }

    public DbContextOptionsBuilder<TContext> Builder<TContext>()
        where TContext : DbContext
    {
        DbContextOptionsBuilder<TContext> builder = new();
        return _sqlServer is null ? builder.UseSqlite(_sqlite!) : builder.UseSqlServer(_sqlServer.ConnectionString);
    }

    public void Dispose()
    {
        _sqlite?.Dispose();
        if (_sqlServer is null)
        {
            return;
        }

        string database = _sqlServer.InitialCatalog;
        using SqlConnection server = new(new SqlConnectionStringBuilder(_sqlServer.ConnectionString) { InitialCatalog = "master" }.ConnectionString);
        server.Open();
        using SqlCommand drop = server.CreateCommand();
        drop.CommandText = $"IF DB_ID('{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END";
        drop.ExecuteNonQuery();
    }
}
