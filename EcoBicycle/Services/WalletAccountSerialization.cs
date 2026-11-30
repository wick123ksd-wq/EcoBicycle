using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using EcoBicycle.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EcoBicycle.Services
{
    /// <summary>
    /// Serializes financial operations for one customer. SQL Server uses a transaction-owned
    /// application lock so the lock is shared across application instances.
    /// </summary>
    internal static class WalletAccountSerialization
    {
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> LocalLocks = new(StringComparer.Ordinal);

        public static async Task<IDisposable?> AcquireLocalAsync(EcoBicycleContext context, string accountId)
        {
            if (IsSqlServer(context))
                return null;

            var semaphore = LocalLocks.GetOrAdd(accountId, static _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync();
            return new SemaphoreLease(semaphore);
        }

        public static async Task AcquireSqlServerAsync(EcoBicycleContext context, string accountId)
        {
            if (!IsSqlServer(context))
                return;

            var transaction = context.Database.CurrentTransaction
                ?? throw new InvalidOperationException("Wallet serialization requires an active database transaction.");
            var connection = context.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "DECLARE @lockResult int; " +
                                  "EXEC @lockResult = sys.sp_getapplock " +
                                  "@Resource = @resource, @LockMode = 'Exclusive', " +
                                  "@LockOwner = 'Transaction', @LockTimeout = 15000; " +
                                  "SELECT @lockResult;";

            var parameter = command.CreateParameter();
            parameter.ParameterName = "@resource";
            parameter.Value = "EcoBicycle:Wallet:" + accountId;
            command.Parameters.Add(parameter);

            var result = Convert.ToInt32(await command.ExecuteScalarAsync());
            if (result < 0)
                throw new InvalidOperationException($"Could not acquire the customer wallet lock (SQL Server result {result}).");
        }

        private static bool IsSqlServer(EcoBicycleContext context) =>
            string.Equals(context.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal);

        private sealed class SemaphoreLease : IDisposable
        {
            private SemaphoreSlim? _semaphore;

            public SemaphoreLease(SemaphoreSlim semaphore) => _semaphore = semaphore;

            public void Dispose() => Interlocked.Exchange(ref _semaphore, null)?.Release();
        }
    }
}
