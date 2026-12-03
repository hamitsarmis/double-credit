using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Payments.Core.Data;
using Testcontainers.MsSql;

namespace Payments.Tests;

/// <summary>
/// One real SQL Server container for the whole test run. Every test gets its own empty
/// database inside it, so tests cannot see each other's rows.
///
/// Why a real server and not the EF in-memory provider: the fix IS a SQL Server behaviour
/// (a primary key violation, error 2627, inside a transaction). A fake would test nothing.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public async Task<TestDatabase> CreateDatabaseAsync()
    {
        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "ledger_" + Guid.NewGuid().ToString("N"),
        }.ConnectionString;

        var database = new TestDatabase(connectionString);
        await using var db = database.NewContext();
        await db.Database.MigrateAsync(); // the same migrations the Api applies
        return database;
    }
}

public sealed class TestDatabase(string connectionString)
{
    /// <summary>
    /// A new context = a new unit of work with its own connection, which is what each message
    /// delivery gets in the Ledger service. Two contexts model two replicas.
    /// </summary>
    public LedgerDbContext NewContext() =>
        new(new DbContextOptionsBuilder<LedgerDbContext>().UseSqlServer(connectionString).Options);
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "sql-server";
}
