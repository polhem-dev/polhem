using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Form
{
    /// <summary>
    /// Which login account a save may link an employee to.
    /// </summary>
    public class EmployeeAccountLinkTests : IClassFixture<PermittedSharedDbFixture>
    {
        private const string CompanyId = SharedDatabaseState.SeedCompanyId;
        private readonly PermittedSharedDbFixture _fx;

        public EmployeeAccountLinkTests(PermittedSharedDbFixture fx) { _fx = fx; }

        private IDbConnectionManager Connections => _fx.GetRequiredService<IDbConnectionManager>();
        private DbAccess Company => _fx.NewDbAccess(TestUsers.DefaultDatabaseId);

        /// <summary>A form over the employee table, under a name of the deployment's own.</summary>
        private static FormSchema NewSchema()
        {
            var schema = new FormSchema { ProgId = "Staff" };
            schema.Tables!.Add(new FormTable { TableName = "Staff", DbTableName = "ST_EMPLOYEE" });
            return schema;
        }

        private static DataSet NewPayload(params (Guid Employee, Guid User)[] links)
        {
            var dataSet = new DataSet();
            var table = dataSet.Tables.Add("Staff");
            table.Columns.Add(SysFields.RowId, typeof(Guid));
            table.Columns.Add("user_rowid", typeof(Guid));
            foreach (var (employee, user) in links) { table.Rows.Add(employee, user); }
            return dataSet;
        }

        private string? Failure(params (Guid Employee, Guid User)[] links)
            => (Record.Exception(() => EmployeeAccountLink.Check(_fx.Provider, CompanyId, NewSchema(), NewPayload(links))) as UserMessageException)?.MessageKey;

        private void WithAccount(Action<Guid> test)
        {
            string userId = TestUsers.Create(Connections, "lnk");
            Guid rowId = TestUsers.GetRowId(Connections, userId);
            try { test(rowId); }
            finally
            {
                Company.Execute(new DbCommandSpec(DbCommandKind.NonQuery, "DELETE FROM st_employee WHERE user_rowid = {0}", rowId));
                TestUsers.Delete(Connections, userId);
            }
        }

        private Guid StoreEmployee(Guid userRowId)
        {
            Guid rowId = Guid.NewGuid();
            Company.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "INSERT INTO st_employee (sys_rowid, sys_id, sys_name, dept_rowid, user_rowid, sys_company_id) VALUES ({0}, {1}, {2}, {3}, {4}, {5})",
                rowId, "E" + rowId.ToString("N")[..12], "Linked", Guid.Empty, userRowId, CompanyId));
            return rowId;
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account is linked to one employee at most, in the database and within one save")]
        public void Check_AccountLinkedTwice_IsRefused()
            => WithAccount(user =>
            {
                Assert.Null(Failure((Guid.NewGuid(), user)));
                Assert.Equal(PolhemMessages.EmployeeUserLinked, Failure((Guid.NewGuid(), user), (Guid.NewGuid(), user)));

                Guid stored = StoreEmployee(user);
                Assert.Equal(PolhemMessages.EmployeeUserLinked, Failure((Guid.NewGuid(), user)));
                Assert.Null(Failure((stored, user)));
                Assert.Null(Failure((Guid.NewGuid(), Guid.Empty)));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account that does not exist or belongs to another company cannot be linked, but a link already stored can be saved again")]
        public void Check_ForeignAccount_IsRefused()
            => WithAccount(user =>
            {
                Assert.Equal(PolhemMessages.EmployeeUserUnknown, Failure((Guid.NewGuid(), Guid.NewGuid())));

                Company.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "UPDATE st_user SET sys_company_id = {0} WHERE sys_rowid = {1}", "linktest2", user));
                Assert.Equal(PolhemMessages.EmployeeUserUnknown, Failure((Guid.NewGuid(), user)));
                Assert.Null(Failure((StoreEmployee(user), user)));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Saving an employee form runs the check")]
        public void Save_EmployeeWithForeignAccount_IsRefused()
        {
            var session = new SessionInfo
            {
                AccessToken = Guid.NewGuid(), UserId = "link_test", UserName = "link_test", CompanyId = CompanyId,
                ExpiredAt = DateTime.UtcNow.AddHours(1),
            };
            _fx.GetRequiredService<ISessionInfoService>().Set(session);
            var bo = new FormBusinessObject(TestBusinessObjectContext.Create(_fx), session.AccessToken, "Employee");
            var dataSet = bo.GetNewData(new GetNewDataArgs()).DataSet!;
            var table = dataSet.Tables["Employee"]!;
            if (!table.Columns.Contains("user_rowid")) { table.Columns.Add("user_rowid", typeof(Guid)); }
            table.Rows[0][SysFields.Id] = "E" + Guid.NewGuid().ToString("N")[..12];
            table.Rows[0][SysFields.Name] = "Linked";
            table.Rows[0]["user_rowid"] = Guid.NewGuid();

            var ex = Assert.Throws<UserMessageException>(() => bo.Save(new SaveArgs { DataSet = dataSet }));

            Assert.Equal(PolhemMessages.EmployeeUserUnknown, ex.MessageKey);
        }
    }
}
