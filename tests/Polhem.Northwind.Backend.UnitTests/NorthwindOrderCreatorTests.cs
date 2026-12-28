using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Definition;

namespace Polhem.Northwind.Backend.UnitTests
{
    /// <summary>
    /// The order's creator is the account that saved it first. A caller neither chooses it nor changes it, and every
    /// account that may read an order reads the creator's name.
    /// </summary>
    [Collection(NorthwindSeedCollection.Name)]
    public sealed class NorthwindOrderCreatorTests : IDisposable
    {
        private const string Head = NorthwindCredentials.CompanyId;
        private const string Subsidiary = NorthwindCredentials.SubsidiaryCompanyId;
        private const string Creator = SysFields.InsertUserRowId;

        private readonly NorthwindSession _demo;
        private readonly List<Guid> _created = [];

        public NorthwindOrderCreatorTests(NorthwindSeedFixture fixture)
        {
            _demo = new NorthwindSession(fixture.Services);
            _demo.Seed();
        }

        // The database is shared with the other seed tests.
        public void Dispose()
        {
            foreach (var rowId in _created)
            {
                _demo.Execute("DELETE FROM ft_order_detail WHERE sys_master_rowid = {0}", rowId);
                _demo.Execute("DELETE FROM ft_order WHERE sys_rowid = {0}", rowId);
            }
        }

        [Theory]
        [InlineData(Head, NorthwindCredentials.UserId, NorthwindCredentials.DisplayName)]
        [InlineData(Subsidiary, NorthwindCredentials.UserId, NorthwindCredentials.DisplayName)]
        [InlineData(Subsidiary, NorthwindCredentials.SubsidiaryUserId, NorthwindCredentials.SubsidiaryDisplayName)]
        [DisplayName("A new order shows the signed-in account as its creator, also when the account is granted from the head company")]
        public void Save_NewOrder_ShowsTheSignedInAccount(string companyId, string userId, string name)
        {
            var token = _demo.SignIn(companyId, userId);

            var rowId = Save(token, NewOrder(token, companyId));

            var order = _demo.Load(token, "Order", rowId).Tables["Order"]!.Rows[0];
            Assert.Equal(name, ValueUtilities.CStr(order["ref_insert_user_name"]));
            Assert.Equal(userId, ValueUtilities.CStr(order["ref_insert_user_id"]));
        }

        public static TheoryData<string, bool> PayloadColumns => new()
        {
            { Creator, false },
            { Creator, true },
            { "SYS_INSERT_USER_ROWID", false },
            { "Sys_Insert_User_RowId", true },
        };

        [Theory]
        [MemberData(nameof(PayloadColumns))]
        [DisplayName("The creator a caller sends with a new order is ignored, whatever the letter case or type of the column")]
        public void Save_NewOrderWithCreator_IgnoresIt(string column, bool asText)
        {
            var token = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var dataSet = NewOrder(token, Head);
            SetCreator(dataSet, column, asText, Account(NorthwindCredentials.ZhTwUserId));

            var rowId = Save(token, dataSet);

            Assert.Equal(Account(NorthwindCredentials.UserId), StoredCreator(rowId));
        }

        [Fact]
        [DisplayName("A second creator column of another letter case does not let a caller choose the creator")]
        public void Save_NewOrderWithSecondCreatorColumn_IgnoresBoth()
        {
            var token = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var dataSet = NewOrder(token, Head);
            AddCreatorColumn(dataSet, "SYS_INSERT_USER_ROWID");
            dataSet.Tables["Order"]!.Rows[0][Creator] = Account(NorthwindCredentials.ZhTwUserId);

            var rowId = Save(token, dataSet);

            Assert.Equal(Account(NorthwindCredentials.UserId), StoredCreator(rowId));
        }

        [Fact]
        [DisplayName("Two creator columns that both differ in letter case are refused, and no order is stored")]
        public void Save_NewOrderWithAmbiguousCreatorColumns_IsRefused()
        {
            var token = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var dataSet = NewOrder(token, Head);
            dataSet.Tables["Order"]!.Columns.Remove(Creator);
            AddCreatorColumn(dataSet, "SYS_INSERT_USER_ROWID");
            AddCreatorColumn(dataSet, "Sys_Insert_User_RowId");
            var rowId = ValueUtilities.CGuid(dataSet.Tables["Order"]!.Rows[0][SysFields.RowId]);

            Assert.ThrowsAny<Exception>(() => Save(token, dataSet));

            Assert.Equal(0, ValueUtilities.CInt(_demo.Scalar("SELECT COUNT(*) FROM ft_order WHERE sys_rowid = {0}", rowId) ?? 0));
        }

        [Fact]
        [DisplayName("A payload without the creator column still records the creator")]
        public void Save_NewOrderWithoutCreatorColumn_RecordsIt()
        {
            var token = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var dataSet = NewOrder(token, Head);
            dataSet.Tables["Order"]!.Columns.Remove(Creator);

            var rowId = Save(token, dataSet);

            Assert.Equal(Account(NorthwindCredentials.UserId), StoredCreator(rowId));
        }

        [Theory]
        [MemberData(nameof(PayloadColumns))]
        [DisplayName("Another account's edit keeps the creator, whatever creator the payload names")]
        public void Save_EditByAnotherAccount_KeepsTheCreator(string column, bool asText)
        {
            var owner = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var rowId = Save(owner, NewOrder(owner, Head));
            var other = _demo.SignIn(Head, NorthwindCredentials.ZhTwUserId);
            var dataSet = _demo.Load(other, "Order", rowId);
            SetCreator(dataSet, column, asText, Account(NorthwindCredentials.ZhTwUserId));
            dataSet.AcceptChanges();
            dataSet.Tables["Order"]!.Rows[0]["freight"] = 7m;

            _demo.Form(other, "Order").Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(Account(NorthwindCredentials.UserId), StoredCreator(rowId));
            Assert.Equal(7m, ValueUtilities.CDecimal(_demo.Scalar("SELECT freight FROM ft_order WHERE sys_rowid = {0}", rowId) ?? 0m));
        }

        [Fact]
        [DisplayName("An edit of the lines alone, which recomputes the total, keeps the creator")]
        public void Save_DetailEditWithUnchangedMaster_KeepsTheCreator()
        {
            var owner = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var rowId = Save(owner, NewOrder(owner, Head));
            var other = _demo.SignIn(Head, NorthwindCredentials.ZhTwUserId);
            var dataSet = _demo.Load(other, "Order", rowId);
            dataSet.Tables["Order"]!.Rows[0][Creator] = Account(NorthwindCredentials.ZhTwUserId);
            dataSet.AcceptChanges();
            dataSet.Tables["OrderDetail"]!.Rows[0]["quantity"] = 5;

            _demo.Form(other, "Order").Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(Account(NorthwindCredentials.UserId), StoredCreator(rowId));
            Assert.Equal(5 * 10m, ValueUtilities.CDecimal(_demo.Scalar("SELECT total_amount FROM ft_order WHERE sys_rowid = {0}", rowId) ?? 0m));
        }

        [Fact]
        [DisplayName("An order without a creator shows none, and an edit does not make the editor its creator")]
        public void Save_EditOfOrderWithoutCreator_LeavesItBlank()
        {
            var token = _demo.SignIn(Head, NorthwindCredentials.UserId);
            var rowId = Save(token, NewOrder(token, Head));
            _demo.Execute("UPDATE ft_order SET sys_insert_user_rowid = {0} WHERE sys_rowid = {1}", Guid.Empty, rowId);
            var dataSet = _demo.Load(token, "Order", rowId);
            Assert.Equal(string.Empty, ValueUtilities.CStr(dataSet.Tables["Order"]!.Rows[0]["ref_insert_user_name"]));
            dataSet.Tables["Order"]!.Rows[0]["freight"] = 3m;

            _demo.Form(token, "Order").Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(Guid.Empty, StoredCreator(rowId));
        }

        [Fact]
        [DisplayName("An account that may not read the User form still reads orders and their creators")]
        public void Order_AccountWithoutUserPermission_ShowsCreators()
        {
            var token = _demo.SignIn(Head, NorthwindCredentials.ReadOnlyUserId);
            Assert.ThrowsAny<Exception>(() => _demo.List(token, "User"));

            var names = _demo.List(token, "Order").Rows.Cast<DataRow>()
                .Select(row => ValueUtilities.CStr(row["ref_insert_user_name"])).Distinct().Order(StringComparer.Ordinal);
            var order = _demo.Load(token, "Order", _demo.RowId(Head, "ft_order", "10248")).Tables["Order"]!.Rows[0];

            Assert.Equal([NorthwindCredentials.DisplayName, NorthwindCredentials.ZhTwDisplayName], names);
            Assert.Equal(NorthwindCredentials.DisplayName, ValueUtilities.CStr(order["ref_insert_user_name"]));
        }

        [Fact]
        [DisplayName("The subsidiary's own account reads the names of the head company's accounts that created its orders")]
        public void OrderList_SubsidiaryAccount_ShowsGrantedCreators()
        {
            var token = _demo.SignIn(Subsidiary, NorthwindCredentials.SubsidiaryUserId);

            var names = _demo.List(token, "Order").Rows.Cast<DataRow>()
                .ToDictionary(row => ValueUtilities.CStr(row["sys_id"]), row => ValueUtilities.CStr(row["ref_insert_user_name"]));

            Assert.Equal(NorthwindCredentials.SubsidiaryDisplayName, names["A-0001"]);
            Assert.Equal(NorthwindCredentials.DisplayName, names["A-0002"]);
            Assert.Equal(NorthwindCredentials.ZhTwDisplayName, names["A-0003"]);
        }

        private DataSet NewOrder(Guid token, string companyId)
        {
            var dataSet = _demo.Form(token, "Order").GetNewData(new GetNewDataArgs()).DataSet!;
            var master = dataSet.Tables["Order"]!.Rows[0];
            master["customer_rowid"] = _demo.RowId(companyId, "ft_customer", companyId == Head ? "ALFKI" : "FORMOSA");
            var line = dataSet.Tables["OrderDetail"]!.NewRow();
            line[SysFields.RowId] = Guid.NewGuid();
            line[SysFields.MasterRowId] = master[SysFields.RowId];
            line["product_rowid"] = _demo.RowId(companyId, "ft_product", companyId == Head ? "P003" : "A101");
            line["quantity"] = 1;
            line["unit_price"] = 10m;
            line["discount"] = 0m;
            dataSet.Tables["OrderDetail"]!.Rows.Add(line);
            return dataSet;
        }

        private Guid Save(Guid token, DataSet dataSet)
        {
            var rowId = ValueUtilities.CGuid(dataSet.Tables["Order"]!.Rows[0][SysFields.RowId]);
            _created.Add(rowId);
            _demo.Form(token, "Order").Save(new SaveArgs { DataSet = dataSet });
            return rowId;
        }

        // A caller of the API chooses the name and the type of its payload's columns.
        private static void SetCreator(DataSet dataSet, string column, bool asText, Guid userRowId)
        {
            var master = dataSet.Tables["Order"]!;
            master.Columns.Remove(Creator);
            master.Columns.Add(column, asText ? typeof(string) : typeof(Guid));
            master.Rows[0][column] = asText ? userRowId.ToString() : userRowId;
        }

        private void AddCreatorColumn(DataSet dataSet, string name)
        {
            var master = dataSet.Tables["Order"]!;
            master.Columns.Add(name, typeof(Guid));
            master.Rows[0][name] = Account(NorthwindCredentials.ZhTwUserId);
        }

        private Guid Account(string userId) => _demo.RowId(Head, "st_user", userId);

        private Guid StoredCreator(Guid orderRowId)
            => ValueUtilities.CGuid(_demo.Scalar("SELECT sys_insert_user_rowid FROM ft_order WHERE sys_rowid = {0}", orderRowId)!);
    }
}
