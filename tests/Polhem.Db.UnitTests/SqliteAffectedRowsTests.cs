using System.ComponentModel;
using System.Data.Common;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Tests.Shared;

namespace Polhem.Db.UnitTests
{
    /// <summary>
    /// Verifies that a statement which changes no rows does not report the count of an earlier write on SQLite.
    /// </summary>
    /// <remarks>
    /// Each test holds one connection for the earlier write and the statement under test: with a pooled connection the
    /// stale count shows only when the pool happens to hand back the same one.
    /// </remarks>
    public class SqliteAffectedRowsTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public SqliteAffectedRowsTests(SharedDbFixture fx) { _fx = fx; }

        private DbConnection OpenConnection()
        {
            var connection = _fx.GetRequiredService<IDbConnectionManager>()
                .CreateConnection(TestDbConventions.GetDatabaseId(DatabaseType.SQLite));
            connection.Open();
            return connection;
        }

        private static DbCommandSpec NonQuery(string sql) => new(DbCommandKind.NonQuery, sql);

        /// <summary>Creates a temporary table, which goes away with the connection, and writes two rows to it.</summary>
        private static string WriteTwoRows(DbAccess dbAccess)
        {
            var table = $"t_affected_{Guid.NewGuid():N}";
            dbAccess.Execute(NonQuery($"CREATE TEMP TABLE {table} (id INTEGER)"));
            var inserted = dbAccess.Execute(NonQuery($"INSERT INTO {table} (id) SELECT 1 UNION ALL SELECT 2"));
            Assert.Equal(2, inserted.RowsAffected);
            return table;
        }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("CREATE TEMP TABLE {0}_other (id INTEGER)")]
        [InlineData("ALTER TABLE {0} ADD COLUMN note TEXT")]
        [InlineData("DROP TABLE {0}")]
        [DisplayName("Execute reports 0 rows for DDL that follows a write on the same connection")]
        public void Execute_DdlAfterWrite_ReportsZero(string ddl)
        {
            using var connection = OpenConnection();
            var dbAccess = new DbAccess(connection, DatabaseType.SQLite);
            var table = WriteTwoRows(dbAccess);

            var result = dbAccess.Execute(NonQuery(ddl.Replace("{0}", table, StringComparison.Ordinal)));

            Assert.Equal(0, result.RowsAffected);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("ExecuteAsync reports 0 rows for DDL that follows a write on the same connection")]
        public async Task ExecuteAsync_DdlAfterWrite_ReportsZero()
        {
            using var connection = OpenConnection();
            var dbAccess = new DbAccess(connection, DatabaseType.SQLite);
            var table = WriteTwoRows(dbAccess);

            var result = await dbAccess.ExecuteAsync(NonQuery($"DROP TABLE {table}"));

            Assert.Equal(0, result.RowsAffected);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A batch in a transaction counts only the rows its statements changed")]
        public void ExecuteBatch_WriteThenDdl_CountsOnlyChangedRows()
        {
            using var connection = OpenConnection();
            var dbAccess = new DbAccess(connection, DatabaseType.SQLite);
            var table = WriteTwoRows(dbAccess);
            var batch = new DbBatchSpec { UseTransaction = true };
            batch.Commands.Add(NonQuery($"UPDATE {table} SET id = id + 10"));
            batch.Commands.Add(NonQuery($"ALTER TABLE {table} ADD COLUMN note TEXT"));
            batch.Commands.Add(NonQuery($"DELETE FROM {table} WHERE id = 11"));

            var result = dbAccess.ExecuteBatch(batch);

            Assert.Equal([2, 0, 1], result.Results.Select(r => r.RowsAffected));
            Assert.Equal(3, result.RowsAffectedSum);
        }
    }
}
