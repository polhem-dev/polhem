using System.ComponentModel;
using Polhem.Core;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// DetailRowLinkRepository across the database providers: a role grant stored without its role's row id is linked
    /// to the role of its company, and one whose role does not exist is left alone.
    /// </summary>
    public class DetailRowLinkRepositoryTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;
        public DetailRowLinkRepositoryTests(SharedDbFixture fx) { _fx = fx; }

        private void RunLink(DatabaseType dbType)
        {
            var databaseId = TestDbConventions.GetDatabaseId(dbType, "company");
            var dbAccess = _fx.NewDbAccess(databaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);

            string suffix = Guid.NewGuid().ToString("N")[..6];
            string roleId = $"LINK_{suffix}";
            string company = SharedDatabaseState.SeedCompanyId;
            var roleRowId = Guid.NewGuid();
            var linkedRowId = Guid.NewGuid();
            var orphanRowId = Guid.NewGuid();
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO {Q("st_role")} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}) " +
                "VALUES ({0}, {1}, {2}, {3})", roleRowId, company, roleId, roleId));
            foreach (var (rowId, role) in new[] { (linkedRowId, roleId), (orphanRowId, $"GONE_{suffix}") })
            {
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"INSERT INTO {Q("st_role_grant")} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q("role_id")}, " +
                    $"{Q("model_id")}, {Q("action")}, {Q("scope")}) VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}})",
                    rowId, company, role, "LinkModel", 2, 0));
            }

            try
            {
                var repository = new DetailRowLinkRepository(
                    TestRepositoryContext.Create(_fx.GetRequiredService<IDbConnectionManager>()), Guid.Empty, string.Empty);

                int linked = repository.LinkUnlinkedRows(databaseId, "st_role_grant", "st_role", "role_id");

                // On Oracle every test process shares one schema, and the database initialization test of
                // Polhem.Hosting links the same table, so it can link this row first and leave none to count here.
                if (dbType != DatabaseType.Oracle) { Assert.True(linked >= 1); }
                Assert.Equal(roleRowId, ReadLink(dbAccess, dbType, linkedRowId));
                Assert.NotEqual(roleRowId, ReadLink(dbAccess, dbType, orphanRowId));

                repository.LinkUnlinkedRows(databaseId, "st_role_grant", "st_role", "role_id");
                Assert.Equal(roleRowId, ReadLink(dbAccess, dbType, linkedRowId));
            }
            finally
            {
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"DELETE FROM {Q("st_role_grant")} WHERE {Q(SysFields.RowId)} IN ({{0}}, {{1}})", linkedRowId, orphanRowId));
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"DELETE FROM {Q("st_role")} WHERE {Q(SysFields.RowId)} = {{0}}", roleRowId));
            }
        }

        private static Guid ReadLink(DbAccess dbAccess, DatabaseType dbType, Guid rowId)
        {
            var value = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT {dbType.QuoteIdentifier(SysFields.MasterRowId)} FROM {dbType.QuoteIdentifier("st_role_grant")} " +
                $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}}", rowId)).Scalar;
            return value is null or DBNull ? Guid.Empty : ValueUtilities.CGuid(value);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Unlinked role grants are linked to their role on SQL Server")]
        public void Link_SqlServer() => RunLink(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("Unlinked role grants are linked to their role on PostgreSQL")]
        public void Link_PostgreSql() => RunLink(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Unlinked role grants are linked to their role on SQLite")]
        public void Link_Sqlite() => RunLink(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("Unlinked role grants are linked to their role on MySQL")]
        public void Link_MySql() => RunLink(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("Unlinked role grants are linked to their role on Oracle")]
        public void Link_Oracle() => RunLink(DatabaseType.Oracle);
    }
}
