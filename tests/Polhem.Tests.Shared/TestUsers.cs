using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Creates and removes test-owned <c>st_user</c> rows, owned by the seed company
    /// <see cref="SharedDatabaseState.SeedCompanyId"/>, in a company database: by default
    /// <see cref="DefaultDatabaseId"/>, the database the seed company's data lives in for SQL Server.
    /// </summary>
    /// <remarks>
    /// WARNING: a test that modifies a user row must **not touch the seed user '001'**. Parallel test processes
    /// share the physical database, so sharing one row always races (this happened: when a flag test and a BO test
    /// changed '001' at the same time, each read the other's value). Each test creates its own row and deletes it.
    /// </remarks>
    public static class TestUsers
    {
        /// <summary>
        /// The company database a BO test's session reaches for the seed company: the SQL Server one, which the
        /// fixture's <c>common</c> database points the seed company to.
        /// </summary>
        public static readonly string DefaultDatabaseId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Company);

        /// <summary>
        /// Creates a user row with a unique account and returns its <c>sys_id</c>.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="prefix">The account prefix, which identifies the originating test in the database.</param>
        public static string Create(IDbConnectionManager connectionManager, string prefix)
            => Create(connectionManager, prefix, DefaultDatabaseId);

        /// <summary>
        /// Creates a user row with a unique account in the given database and returns its <c>sys_id</c>.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="prefix">The account prefix, which identifies the originating test in the database.</param>
        /// <param name="databaseId">The database holding the <c>st_user</c> table, such as one provider's company database.</param>
        public static string Create(IDbConnectionManager connectionManager, string prefix, string databaseId)
        {
            var dbType = connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string tbl = dbType.QuoteIdentifier("st_user");
            string colRowId = dbType.QuoteIdentifier(SysFields.RowId);
            string colId = dbType.QuoteIdentifier(SysFields.Id);
            string colName = dbType.QuoteIdentifier(SysFields.Name);
            string colPwd = dbType.QuoteIdentifier("password");
            string colEmail = dbType.QuoteIdentifier("email");
            string colNote = dbType.QuoteIdentifier("note");
            string colTimeZone = dbType.QuoteIdentifier("time_zone");
            string colCulture = dbType.QuoteIdentifier("culture");
            string colCompany = dbType.QuoteIdentifier(SysFields.CompanyId);

            // The password, email and note columns get a single space rather than an empty string. Oracle treats ''
            // as NULL, which violates the NOT NULL constraint; elsewhere it stays a one-character string.
            // `enabled`, `is_projection` and `sys_insert_time` are left out on purpose so the column defaults apply.
            string sysId = $"{prefix}-{Guid.NewGuid():N}"[..20];
            string sql = $"INSERT INTO {tbl} ({colRowId}, {colCompany}, {colId}, {colName}, {colPwd}, {colEmail}, {colNote}, {colTimeZone}, {colCulture}) " +
                         $"VALUES ({{0}}, {{1}}, {{2}}, {{3}}, ' ', ' ', ' ', 'Asia/Taipei', 'zh-TW')";
            new DbAccess(databaseId, connectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, Guid.NewGuid(), SharedDatabaseState.SeedCompanyId, sysId, "測試使用者"));
            return sysId;
        }

        /// <summary>
        /// Reads the row id of a user row; <see cref="Guid.Empty"/> when there is none.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="sysId">The account.</param>
        /// <param name="databaseId">The database holding the row.</param>
        public static Guid GetRowId(IDbConnectionManager connectionManager, string sysId, string? databaseId = null)
        {
            databaseId ??= DefaultDatabaseId;
            var dbType = connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(SysFields.RowId)} FROM {dbType.QuoteIdentifier("st_user")} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{0}}";
            var scalar = new DbAccess(databaseId, connectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, sysId)).Scalar;
            return scalar switch
            {
                Guid g => g,
                byte[] { Length: 16 } b => new Guid(b),
                string s when Guid.TryParse(s, out var parsed) => parsed,
                _ => Guid.Empty,
            };
        }

        /// <summary>
        /// Overwrites the stored password hash of a test-owned user row.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="sysId">The account.</param>
        /// <param name="storedHash">The value to store in <c>st_user.password</c>, as the verifier would read it.</param>
        /// <param name="databaseId">The database holding the row.</param>
        public static void SetPasswordHash(IDbConnectionManager connectionManager, string sysId, string storedHash,
            string? databaseId = null)
            => SetColumn(connectionManager, sysId, "password", storedHash, databaseId ?? DefaultDatabaseId);

        /// <summary>
        /// Overwrites the display name of a test-owned user row.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="sysId">The account.</param>
        /// <param name="name">The new <c>sys_name</c>.</param>
        /// <param name="databaseId">The database holding the row.</param>
        public static void SetName(IDbConnectionManager connectionManager, string sysId, string name,
            string? databaseId = null)
            => SetColumn(connectionManager, sysId, SysFields.Name, name, databaseId ?? DefaultDatabaseId);

        /// <summary>
        /// Reads the stored password hash of a user row.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="sysId">The account.</param>
        /// <param name="databaseId">The database holding the row.</param>
        public static string GetPasswordHash(IDbConnectionManager connectionManager, string sysId,
            string? databaseId = null)
        {
            databaseId ??= DefaultDatabaseId;
            var dbType = connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier("password")} FROM {dbType.QuoteIdentifier("st_user")} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{0}}";
            var scalar = new DbAccess(databaseId, connectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, sysId)).Scalar;
            return scalar is null or DBNull ? string.Empty : (string)scalar;
        }

        private static void SetColumn(IDbConnectionManager connectionManager, string sysId, string column, string value,
            string databaseId)
        {
            var dbType = connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"UPDATE {dbType.QuoteIdentifier("st_user")} SET {dbType.QuoteIdentifier(column)} = {{0}} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{1}}";
            new DbAccess(databaseId, connectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, value, sysId));
        }

        /// <summary>
        /// Removes the given user row. Used for cleanup; a missing row is not an error.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="sysId">The account of the user to remove.</param>
        public static void Delete(IDbConnectionManager connectionManager, string sysId)
            => Delete(connectionManager, sysId, DefaultDatabaseId);

        /// <summary>
        /// Removes the given user row from the given database. Used for cleanup; a missing row is not an error.
        /// </summary>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="sysId">The account of the user to remove.</param>
        /// <param name="databaseId">The database holding the row.</param>
        public static void Delete(IDbConnectionManager connectionManager, string sysId, string databaseId)
        {
            var dbType = connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"DELETE FROM {dbType.QuoteIdentifier("st_user")} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{0}}";
            new DbAccess(databaseId, connectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, sysId));
        }
    }
}
