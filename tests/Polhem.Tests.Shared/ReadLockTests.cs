using Microsoft.Data.SqlClient;
using Polhem.Core;
using Polhem.Definition.Database;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Decides whether the tests that need a SQL Server query to wait for a lock can run.
    /// </summary>
    /// <remarks>
    /// With <c>READ_COMMITTED_SNAPSHOT</c> on, a query reads the last committed version of a locked row instead of waiting
    /// for it, so such a test cannot reach the state it checks. CI never skips them: if its databases had the option on,
    /// the tests would fail there rather than disappear.
    /// </remarks>
    public static class ReadLockTests
    {
        private static readonly Lazy<string?> s_skipReason = new(() => GetSkipReason(
            string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase),
            Environment.GetEnvironmentVariable(TestDbConventions.GetConnectionStringEnvVar(DatabaseType.SQLServer)),
            FindRowVersionDatabases));

        /// <summary>
        /// Gets why the tests are skipped, or <c>null</c> when they run. The databases are asked once per process.
        /// </summary>
        public static string? SkipReason => s_skipReason.Value;

        /// <summary>
        /// Returns why the tests are skipped, or <c>null</c> when they run.
        /// </summary>
        /// <param name="inCi">Whether the tests run in CI.</param>
        /// <param name="connectionString">The SQL Server connection string template, or <c>null</c> when none is set.</param>
        /// <param name="findRowVersionDatabases">Returns the test databases that have the option on.</param>
        public static string? GetSkipReason(bool inCi, string? connectionString, Func<string, IReadOnlyList<string>> findRowVersionDatabases)
        {
            if (inCi || string.IsNullOrEmpty(connectionString))
                return null;
            var databases = findRowVersionDatabases(connectionString);
            return databases.Count == 0
                ? null
                : $"Skipped – READ_COMMITTED_SNAPSHOT is on for {string.Join(", ", databases)}, so no query waits for a lock; CI runs this test";
        }

        private static List<string> FindRowVersionDatabases(string connectionString)
        {
            var found = new List<string>();
            try
            {
                using var connection = new SqlConnection(StringUtilities.Replace(connectionString, "{@DbName}", "master"));
                connection.Open();
                using var command = new SqlCommand(
                    "SELECT name FROM sys.databases WHERE name IN ('common', 'company') AND is_read_committed_snapshot_on = 1 ORDER BY name", connection);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    found.Add(reader.GetString(0));
            }
            catch (SqlException ex)
            {
                // The test then runs and reports the server it cannot reach, which says more than a skip.
                Console.WriteLine($"ReadLockTests: could not read READ_COMMITTED_SNAPSHOT — {ex.Message}");
            }
            return found;
        }
    }
}
