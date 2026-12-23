using System.ComponentModel;
using System.Data;
using System.Globalization;
using Polhem.Core.Data;
using Polhem.Definition.Database;
using Polhem.Tests.Shared;

namespace Polhem.Db.UnitTests
{
    /// <summary>
    /// A PostgreSQL <c>date</c> column reads into a <see cref="DateTime"/> column on every <c>DbAccess</c> path that
    /// returns a table, although Npgsql reports it as <see cref="DateOnly"/>, which a <see cref="DataColumn"/> cannot
    /// convert and neither wire format can carry in a table.
    /// </summary>
    public class PostgreSqlDateColumnReadTests : IClassFixture<SharedDbFixture>
    {
        private const string TableName = "pg_date_read_test";
        private const string SelectSql = $"SELECT id, order_date, due_date, created_at FROM {TableName} ORDER BY id";

        private static readonly DateTime s_day = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Unspecified);
        private static readonly DateTime s_instant = new(2026, 12, 23, 13, 45, 0, DateTimeKind.Unspecified);

        private static readonly string[] s_columns = ["id", "order_date", "due_date", "created_at"];

        private readonly SharedDbFixture _fx;

        public PostgreSqlDateColumnReadTests(SharedDbFixture fx) { _fx = fx; }

        [DbTheory(DatabaseType.PostgreSQL)]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        [DisplayName("PostgreSQL: a date column reads as DateTime at midnight, in place and with its rows unchanged")]
        public Task Execute_DateColumn_ReadsAsDateTime(bool isAsync, bool withColumnTypes)
            => WithTableAsync(async dbAccess =>
            {
                var spec = new DbCommandSpec(DbCommandKind.DataTable, SelectSql);
                if (withColumnTypes) { spec.ColumnTypes["id"] = typeof(int); }
                spec.DateColumns.Add("order_date");

                var table = await ReadAsync(dbAccess, spec, isAsync);

                Assert.Equal(s_columns, table.Columns.Cast<DataColumn>().Select(c => c.ColumnName));
                foreach (string name in s_columns.Skip(1))
                {
                    Assert.Equal(typeof(DateTime), table.Columns[name]!.DataType);
                    Assert.Equal(DataSetDateTime.Unspecified, table.Columns[name]!.DateTimeMode);
                }
                Assert.Equal(FieldDbType.Date, table.Columns["order_date"]!.GetDeclaredFieldDbType());
                Assert.Null(table.Columns["due_date"]!.GetDeclaredFieldDbType());
                Assert.Single(table.Columns.Cast<DataColumn>().Select(c => c.ReadOnly).Distinct());
                Assert.Equal(2, table.Rows.Count);
                Assert.All(table.Rows.Cast<DataRow>(), row => Assert.Equal(DataRowState.Unchanged, row.RowState));
                Assert.Equal(s_day, table.Rows[0]["order_date"]);
                Assert.Equal(s_day, table.Rows[0]["due_date"]);
                Assert.Equal(s_instant, table.Rows[0]["created_at"]);
                Assert.Equal(s_day.AddDays(1), table.Rows[1]["order_date"]);
                Assert.Equal(DBNull.Value, table.Rows[1]["due_date"]);
            });

        [DbTheory(DatabaseType.PostgreSQL)]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("PostgreSQL: a date column declared as DateTime in ColumnTypes reads instead of throwing")]
        public Task Execute_DateColumnDeclaredDateTime_Reads(bool isAsync)
            => WithTableAsync(async dbAccess =>
            {
                var spec = new DbCommandSpec(DbCommandKind.DataTable, SelectSql);
                spec.ColumnTypes["order_date"] = typeof(DateTime);

                var table = await ReadAsync(dbAccess, spec, isAsync);

                Assert.Equal(s_day, table.Rows[0]["order_date"]);
            });

        [DbTheory(DatabaseType.PostgreSQL)]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("PostgreSQL: a result without rows has DateTime columns for its date columns")]
        public Task Execute_NoRows_DateColumnIsDateTime(bool isAsync)
            => WithTableAsync(async dbAccess =>
            {
                var table = await ReadAsync(dbAccess,
                    new DbCommandSpec(DbCommandKind.DataTable, $"SELECT order_date FROM {TableName} WHERE id < 0"), isAsync);

                Assert.Empty(table.Rows);
                Assert.Equal(typeof(DateTime), table.Columns["order_date"]!.DataType);
            });

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("PostgreSQL: a date column read by a caller's SQL can be filtered and written with a DateTime")]
        public Task Execute_DateColumn_SupportsFilterAndWrite()
            => WithTableAsync(async dbAccess =>
            {
                var table = await ReadAsync(dbAccess, new DbCommandSpec(DbCommandKind.DataTable, SelectSql), isAsync: false);

                Assert.Single(table.Select("order_date > #2026-12-23#"));
                table.Rows[0]["order_date"] = s_day.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                Assert.Equal(s_day.AddDays(7), table.Rows[0]["order_date"]);
            });

        private static async Task<DataTable> ReadAsync(DbAccess dbAccess, DbCommandSpec spec, bool isAsync)
            => (isAsync ? await dbAccess.ExecuteAsync(spec) : dbAccess.Execute(spec)).Table!;

        private async Task WithTableAsync(Func<DbAccess, Task> body)
        {
            var dbAccess = _fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.PostgreSQL));
            Run(dbAccess, $"DROP TABLE IF EXISTS {TableName}");
            // The date is part of the key: a read that turned key information into constraints would fail here, since a
            // column in a constraint cannot be replaced.
            Run(dbAccess, $"CREATE TABLE {TableName} (id INTEGER NOT NULL, order_date DATE NOT NULL, due_date DATE NULL, "
                + "created_at TIMESTAMP NOT NULL, PRIMARY KEY (id, order_date))");
            try
            {
                string insert = $"INSERT INTO {TableName} (id, order_date, due_date, created_at) VALUES ({{0}}, {{1}}, {{2}}, {{3}})";
                Run(dbAccess, insert, 1, new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 23), s_instant);
                Run(dbAccess, $"INSERT INTO {TableName} (id, order_date, created_at) VALUES ({{0}}, {{1}}, {{2}})",
                    2, new DateOnly(2026, 12, 24), s_instant);
                await body(dbAccess);
            }
            finally
            {
                Run(dbAccess, $"DROP TABLE IF EXISTS {TableName}");
            }
        }

        private static void Run(DbAccess dbAccess, string sql, params object[] values)
            => dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));
    }
}
