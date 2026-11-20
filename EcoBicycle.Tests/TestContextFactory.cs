using System;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using EcoBicycle.Data;

namespace EcoBicycle.Tests
{
    /// <summary>
    /// Provides a SQLite in‑memory <see cref="EcoBicycleContext"/> for unit tests.
    /// Each call creates a fresh connection so the schema is recreated for every test.
    /// </summary>
    public static class TestContextFactory
    {
        /// <summary>
        /// Creates a new <see cref="EcoBicycleContext"/> configured to use a fresh
        /// SQLite in‑memory connection. The database schema is ensured to exist.
        /// </summary>
        public static EcoBicycleContext CreateContext()
        {
            // Create a new in‑memory SQLite connection for each context instance.
            var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            var options = new DbContextOptionsBuilder<EcoBicycleContext>()
                .UseSqlite(connection, contextOwnsConnection: true)
                .Options;

            var context = new EcoBicycleContext(options);
            // Ensure a clean schema for this fresh connection.
            context.Database.EnsureCreated();
            return context;
        }
    }
}
