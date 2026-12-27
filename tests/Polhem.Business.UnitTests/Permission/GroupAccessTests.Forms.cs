using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    // What a granted account is to the forms of the company it was let into: a lookup row, an employee's login, a role's user.
    public partial class GroupAccessTests
    {
        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A role that lists a granted account does not pass to the company's own account with the same login id")]
        public void RoleForm_OwnAccountWithSameLoginId_DoesNotTakeTheRole()
        {
            // Within one database the writers take turns, so the two cannot exist together.
            if (!IsApart) { return; }
            Arrange();
            Grant(A);
            InsertRole(A, "acct", _alice);
            InsertUser(Guid.NewGuid(), A, "alice");
            var role = new RoleBusinessObject(Context(true), SignIn(A, Guid.NewGuid()), SysProgIds.Role);
            var rowId = ValueUtilities.CGuid(role.GetList(new GetListArgs { SelectFields = SysFields.RowId }).Table!.Rows[0][SysFields.RowId]);
            var dataSet = role.GetData(new GetDataArgs { RowId = rowId }).DataSet!;
            dataSet.AcceptChanges();
            dataSet.Tables["Role"]!.Rows[0][SysFields.Name] = "Renamed";

            Assert.Equal(PolhemMessages.RoleUserUnknown, Refusal(() => role.Save(new SaveArgs { DataSet = dataSet })));

            Assert.Equal(_alice, ValueUtilities.CGuid(_fx.NewDbAccess(DatabaseOf(A)).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT user_rowid FROM st_user_role WHERE sys_company_id = {0}", A)).Scalar!));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The account lookup offers the granted accounts after the owned ones, page by page, without the ones the company turned off")]
        public void GetLookup_IncludesGrantedAccounts()
        {
            Arrange();
            Guid carol = Guid.NewGuid();
            InsertUser(carol, Head, "carol");
            Grant(A);
            Set(Head, carol, [A], []);

            Assert.Equal(["bob", "alice", "carol"], Lookup(Bo(A), string.Empty, 1, 10).Ids);
            var first = Lookup(Bo(A), string.Empty, 1, 2);
            Assert.Equal(["bob", "alice"], first.Ids);
            Assert.Equal((3, true), (first.Paging.TotalCount, first.Paging.HasMore));
            var second = Lookup(Bo(A), string.Empty, 2, 2, count: false);
            Assert.Equal(["carol"], second.Ids);
            Assert.Equal((null, false), (second.Paging.TotalCount, second.Paging.HasMore));
            Assert.Equal(["alice"], Lookup(Bo(A), "ALI", 1, 10).Ids);
            Assert.Equal(["alice", "carol"], Lookup(Bo(Head), string.Empty, 1, 10).Ids);

            Enable(A, _alice, false);
            Assert.Equal(["bob", "carol"], Lookup(Bo(A), string.Empty, 1, 10).Ids);
            // The form itself still lists the owned accounts only.
            Assert.Equal(["bob"], Bo(A).GetList(new GetListArgs()).Table!.Rows.Cast<DataRow>().Select(row => ValueUtilities.CStr(row[SysFields.Id])));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An employee can be linked to an account granted to the company, and to none that was not or that the company turned off")]
        public void EmployeeLink_GrantedAccount_IsAccepted()
        {
            Arrange();
            Grant(A);
            var names = new[] { SysFields.Id, SysFields.Name, "enabled" };
            string? Link(string companyId)
            {
                var schema = new FormSchema { ProgId = "Staff" };
                schema.Tables!.Add(new FormTable { TableName = "Staff", DbTableName = "st_employee" });
                var dataSet = new DataSet();
                var table = dataSet.Tables.Add("Staff");
                table.Columns.Add(SysFields.RowId, typeof(Guid));
                table.Columns.Add("user_rowid", typeof(Guid));
                table.Rows.Add(Guid.NewGuid(), _alice);
                return (Record.Exception(() => EmployeeAccountLink.Check(Context(true).Services, companyId, schema, dataSet)) as UserMessageException)?.MessageKey;
            }

            Assert.Null(Link(A));
            Assert.Equal(PolhemMessages.EmployeeUserUnknown, Link(B));
            var row = Bo(A).ResolveRelationRow(_alice, names)!;
            Assert.Equal(("alice", "Name of alice", true), (row[SysFields.Id], row[SysFields.Name], row["enabled"]));
            Assert.Null(Bo(B).ResolveRelationRow(_alice, names));

            Enable(A, _alice, false);
            Assert.Equal(PolhemMessages.EmployeeUserUnknown, Link(A));
            Assert.Null(Bo(A).ResolveRelationRow(_alice, names));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A role that lists a granted account can be saved while the company keeps the account out")]
        public void RoleForm_DisabledGrant_StaysSavable()
        {
            Arrange();
            Grant(A);
            InsertRole(A, "acct", _alice);
            Enable(A, _alice, false);
            var role = new RoleBusinessObject(Context(true), SignIn(A, Guid.NewGuid()), SysProgIds.Role);
            var rowId = ValueUtilities.CGuid(role.GetList(new GetListArgs { SelectFields = SysFields.RowId }).Table!.Rows[0][SysFields.RowId]);
            var dataSet = role.GetData(new GetDataArgs { RowId = rowId }).DataSet!;
            dataSet.AcceptChanges();
            dataSet.Tables["Role"]!.Rows[0][SysFields.Name] = "Renamed";

            role.Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(["Renamed"], Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).RoleNames);
        }
    }
}
