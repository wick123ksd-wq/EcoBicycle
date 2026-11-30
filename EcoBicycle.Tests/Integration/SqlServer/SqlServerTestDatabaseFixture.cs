using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using EcoBicycle.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Tests.Integration.SqlServer;

internal sealed class SqlServerTestDatabaseFixture : IAsyncDisposable
{
    private const string LocalDbDataSource = @"(localdb)\MSSQLLocalDB";
    private const string TestDatabasePrefix = "EcoBicycleDb_SqlServerIntegrationTests_";
    private const string ProductionDatabaseName = "EcoBicycleDb";
    private const string OwnershipTableName = "__EcoBicycleSqlServerTestOwnership";
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(15);
    private readonly ConcurrentBag<EcoBicycleContext> _contexts = [];
    private bool _databaseCreatedByThisInvocation;
    private bool _disposed;
    private string? _ownedDatabaseName;

    public const string OptInEnvironmentVariable = "ECOBICYCLE_SQLSERVER_TESTS";

    public Guid RunId { get; }
    public string DatabaseName { get; }

    public static IReadOnlyList<string> RequiredMigrationIds { get; } =
    [
        "20261121065241_InitialCreate",
        "20261125052344_AddManualBankTransferTopUpRequests"
    ];

    private string ConnectionString { get; }
    private string MasterConnectionString { get; }

    public SqlServerTestDatabaseFixture()
    {
        // Constructing this fixture is offline. No SqlConnection or DbContext is created here.
        RunId = Guid.NewGuid();
        DatabaseName = TestDatabasePrefix + RunId.ToString("N");
        ValidateDatabaseName(DatabaseName);
        ConnectionString = new SqlConnectionStringBuilder
        {
            DataSource = LocalDbDataSource,
            InitialCatalog = DatabaseName,
            IntegratedSecurity = true,
            MultipleActiveResultSets = true,
            TrustServerCertificate = true,
            ConnectTimeout = (int)ConnectionTimeout.TotalSeconds,
            Pooling = false
        }.ConnectionString;
        var masterBuilder = new SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = "master"
        };
        MasterConnectionString = masterBuilder.ConnectionString;
        ValidateConnectionTarget();
    }

    public async Task InitializeAsync()
    {
        EnsureOptedIn();
        ValidateConnectionTarget();

        try
        {
            await CreateOwnedDatabaseAsync();
            await using var context = CreateContextCore();
            await CreateAndVerifyOwnershipMarkerAsync();
            await context.Database.MigrateAsync();
            await AssertDatabaseIdentityAsync(context);

            var applied = (await context.Database.GetAppliedMigrationsAsync()).ToHashSet(StringComparer.Ordinal);
            foreach (var migrationId in RequiredMigrationIds)
            {
                if (!applied.Contains(migrationId))
                    throw new InvalidOperationException($"Required test migration '{migrationId}' was not applied.");
            }
        }
        catch (Exception migrationError)
        {
            if (!_databaseCreatedByThisInvocation)
                throw;

            try
            {
                await CleanupOwnedDatabaseAsync();
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException(
                    $"Test database migration failed and exact-name cleanup also failed for '{DatabaseName}'.",
                    migrationError,
                    cleanupError);
            }

            throw;
        }
    }

    public EcoBicycleContext CreateContext()
    {
        EnsureOptedIn();
        ValidateConnectionTarget();
        if (!_databaseCreatedByThisInvocation ||
            !string.Equals(_ownedDatabaseName, DatabaseName, StringComparison.Ordinal))
            throw new InvalidOperationException("The SQL Server test database has not been initialized.");

        return CreateContextCore();
    }

    public async Task<int> OpenConnectionAndGetSessionIdAsync(EcoBicycleContext context)
    {
        EnsureOptedIn();
        ValidateConnectionTarget();
        await context.Database.OpenConnectionAsync();
        return await ReadAndAssertDatabaseIdentityAsync(context);
    }

    public async Task AssertDatabaseIdentityAsync(EcoBicycleContext context)
    {
        EnsureOptedIn();
        ValidateConnectionTarget();
        if (!context.Database.IsSqlServer())
            throw new InvalidOperationException("SQL Server concurrency tests require the SQL Server EF Core provider.");

        await ReadAndAssertDatabaseIdentityAsync(context);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (!_databaseCreatedByThisInvocation)
            return;

        ValidateConnectionTarget();
        await CleanupOwnedDatabaseAsync();
    }

    private EcoBicycleContext CreateContextCore()
    {
        ValidateConnectionTarget();
        var options = new DbContextOptionsBuilder<EcoBicycleContext>()
            .UseSqlServer(ConnectionString, sql => sql.CommandTimeout(25))
            .Options;
        var context = new EcoBicycleContext(options);
        _contexts.Add(context);
        return context;
    }

    private async Task CreateOwnedDatabaseAsync()
    {
        await using var master = new SqlConnection(MasterConnectionString);
        await master.OpenAsync();

        await using (var existsCommand = master.CreateCommand())
        {
            existsCommand.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM sys.databases WHERE name = @databaseName) THEN 1 ELSE 0 END;";
            existsCommand.Parameters.Add(new SqlParameter("@databaseName", DatabaseName));
            if (Convert.ToInt32(await existsCommand.ExecuteScalarAsync()) != 0)
            {
                throw new InvalidOperationException(
                    $"Refusing to use pre-existing SQL Server test database '{DatabaseName}'. No database was modified.");
            }
        }

        ValidateDatabaseName(DatabaseName);
        await using (var createCommand = master.CreateCommand())
        {
            createCommand.CommandText = $"CREATE DATABASE [{DatabaseName}];";
            await createCommand.ExecuteNonQueryAsync();
        }

        // Set ownership only after SQL Server reports CREATE DATABASE succeeded.
        _ownedDatabaseName = DatabaseName;
        _databaseCreatedByThisInvocation = true;

        if (!await DatabaseExistsAsync(master, DatabaseName))
        {
            throw new InvalidOperationException(
                $"SQL Server acknowledged creation, but '{DatabaseName}' was not found in sys.databases.");
        }

        Console.WriteLine($"Created isolated SQL Server test database '{DatabaseName}' for run {RunId:N}.");
    }

    private async Task CreateAndVerifyOwnershipMarkerAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await AssertConnectionDatabaseAsync(connection, DatabaseName);

        await using (var createMarker = connection.CreateCommand())
        {
            createMarker.CommandText = $"CREATE TABLE [dbo].[{OwnershipTableName}] ([RunId] uniqueidentifier NOT NULL PRIMARY KEY);";
            await createMarker.ExecuteNonQueryAsync();
        }

        await using (var insertMarker = connection.CreateCommand())
        {
            insertMarker.CommandText = $"INSERT INTO [dbo].[{OwnershipTableName}] ([RunId]) VALUES (@runId);";
            insertMarker.Parameters.Add(new SqlParameter("@runId", RunId));
            await insertMarker.ExecuteNonQueryAsync();
        }

        await VerifyOwnershipMarkerAsync(connection);
    }

    private async Task CleanupOwnedDatabaseAsync()
    {
        var cleanupContextErrors = new List<Exception>();
        foreach (var context in _contexts)
        {
            try
            {
                await context.DisposeAsync();
            }
            catch (Exception exception)
            {
                cleanupContextErrors.Add(exception);
            }
        }

        if (cleanupContextErrors.Count > 0)
        {
            throw CleanupSkipped(
                "one or more fixture DbContexts could not be disposed, so active connections cannot be ruled out",
                new AggregateException(cleanupContextErrors));
        }

        if (!_databaseCreatedByThisInvocation ||
            !string.Equals(_ownedDatabaseName, DatabaseName, StringComparison.Ordinal) ||
            string.Equals(DatabaseName, ProductionDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw CleanupSkipped("the in-memory ownership state does not match this fixture invocation");
        }

        ValidateDatabaseName(DatabaseName);
        await using var master = new SqlConnection(MasterConnectionString);
        await master.OpenAsync();
        if (!await DatabaseExistsAsync(master, DatabaseName))
        {
            throw CleanupSkipped("the exact generated database no longer exists in sys.databases");
        }

        await using (var ownedDatabase = new SqlConnection(ConnectionString))
        {
            await ownedDatabase.OpenAsync();
            await AssertConnectionDatabaseAsync(ownedDatabase, DatabaseName);
            await VerifyOwnershipMarkerAsync(ownedDatabase);
        }

        // Recheck immediately before issuing DROP, while connected only to master.
        if (!await DatabaseExistsAsync(master, DatabaseName))
        {
            throw CleanupSkipped("the exact generated database disappeared before DROP DATABASE");
        }

        await using (var dropCommand = master.CreateCommand())
        {
            dropCommand.CommandText = $"DROP DATABASE [{DatabaseName}];";
            await dropCommand.ExecuteNonQueryAsync();
        }

        if (await DatabaseExistsAsync(master, DatabaseName))
        {
            throw CleanupSkipped("SQL Server still reports the exact database after DROP DATABASE");
        }

        Console.WriteLine($"Verified isolated SQL Server test database '{DatabaseName}' was removed.");
        _databaseCreatedByThisInvocation = false;
        _ownedDatabaseName = null;
    }

    private InvalidOperationException CleanupSkipped(string reason, Exception? innerException = null) =>
        new($"Cleanup skipped for SQL Server test database '{DatabaseName}': {reason}. The database was left untouched.", innerException);

    private async Task<bool> DatabaseExistsAsync(SqlConnection master, string databaseName)
    {
        await using var command = master.CreateCommand();
        command.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM sys.databases WHERE name = @databaseName) THEN 1 ELSE 0 END;";
        command.Parameters.Add(new SqlParameter("@databaseName", databaseName));
        return Convert.ToInt32(await command.ExecuteScalarAsync()) != 0;
    }

    private static async Task AssertConnectionDatabaseAsync(SqlConnection connection, string expectedDatabase)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_NAME();";
        var currentDatabase = Convert.ToString(await command.ExecuteScalarAsync());
        if (!string.Equals(currentDatabase, expectedDatabase, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing SQL operation in unexpected database '{currentDatabase}'. Expected '{expectedDatabase}'.");
        }
    }

    private async Task VerifyOwnershipMarkerAsync(SqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT_BIG(*) FROM [dbo].[{OwnershipTableName}];";
        if (Convert.ToInt64(await command.ExecuteScalarAsync()) != 1)
        {
            throw CleanupSkipped("the database ownership marker is missing or contains unexpected rows");
        }

        command.CommandText = $"SELECT COUNT_BIG(*) FROM [dbo].[{OwnershipTableName}] WHERE [RunId] = @runId;";
        command.Parameters.Add(new SqlParameter("@runId", RunId));
        if (Convert.ToInt64(await command.ExecuteScalarAsync()) != 1)
        {
            throw CleanupSkipped("the database ownership marker does not contain this run GUID");
        }
    }

    private async Task<int> ReadAndAssertDatabaseIdentityAsync(EcoBicycleContext context)
    {
        var connection = context.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
            await context.Database.OpenConnectionAsync();

        try
        {
            await using DbCommand command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME(), @@SPID;";
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException("SQL Server did not return its database and session identity.");

            var actualDatabase = reader.GetString(0);
            var sessionId = Convert.ToInt32(reader.GetValue(1));
            if (!string.Equals(actualDatabase, DatabaseName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Refusing SQL Server session for unexpected database '{actualDatabase}'.");
            if (sessionId <= 0)
                throw new InvalidOperationException("SQL Server returned an invalid session ID.");

            return sessionId;
        }
        finally
        {
            if (openedHere)
                await context.Database.CloseConnectionAsync();
        }
    }

    private void EnsureOptedIn()
    {
        if (!SqlServerFactAttribute.IsOptedIn())
            throw new InvalidOperationException(
                $"SQL Server test database access requires {OptInEnvironmentVariable}=1.");
    }

    private void ValidateConnectionTarget()
    {
        if (!string.Equals(
                DatabaseName,
                TestDatabasePrefix + RunId.ToString("N"),
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The SQL Server test database name does not match this fixture run GUID.");
        }

        ValidateDatabaseName(DatabaseName);
        var builder = new SqlConnectionStringBuilder(ConnectionString);
        if (!string.Equals(builder.DataSource, LocalDbDataSource, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SQL Server tests may connect only to (localdb)\\MSSQLLocalDB.");
        if (!builder.IntegratedSecurity)
            throw new InvalidOperationException("SQL Server tests require Windows Integrated Authentication.");
        if (!string.Equals(builder.InitialCatalog, DatabaseName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SQL Server test connection catalog does not match the generated test database.");
        if (string.Equals(builder.InitialCatalog, ProductionDatabaseName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("EcoBicycleDb is prohibited as a SQL Server test target.");
    }

    private static void ValidateDatabaseName(string databaseName)
    {
        if (string.Equals(databaseName, ProductionDatabaseName, StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(databaseName, "^EcoBicycleDb_SqlServerIntegrationTests_[0-9a-f]{32}$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("The SQL Server test database name is not an approved generated test name.");
    }
}

internal sealed class SqlServerFactAttribute : Xunit.FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (!IsOptedIn())
            Skip = $"Set {SqlServerTestDatabaseFixture.OptInEnvironmentVariable}=1 to opt into isolated LocalDB concurrency tests.";
    }

    internal static bool IsOptedIn() =>
        string.Equals(
            Environment.GetEnvironmentVariable(SqlServerTestDatabaseFixture.OptInEnvironmentVariable),
            "1",
            StringComparison.Ordinal);
}
