using System.ComponentModel;
using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition.Identity;

namespace Polhem.Northwind.Backend.UnitTests
{
    /// <summary>
    /// The demo is a company group: which account enters which company, that the companies do not see each other's rows,
    /// and that a database from before the subsidiary existed gets it by starting again.
    /// </summary>
    [Collection(NorthwindSeedCollection.Name)]
    public sealed class NorthwindCompanyGroupTests
    {
        private const string Head = NorthwindCredentials.CompanyId;
        private const string Subsidiary = NorthwindCredentials.SubsidiaryCompanyId;

        private static readonly string[] s_companyTables =
        [
            "ft_category", "ft_supplier", "ft_customer", "ft_shipper", "ft_product", "st_department", "st_employee",
            "ft_order", "ft_order_detail", "st_audit_rule", "st_role", "st_role_grant", "st_user_role", "st_user", "st_user_access",
        ];

        private readonly IServiceProvider _services;
        private readonly NorthwindSession _demo;

        public NorthwindCompanyGroupTests(NorthwindSeedFixture fixture)
        {
            _services = fixture.Services;
            _demo = new NorthwindSession(_services);
            _demo.Seed();
        }

        [Fact]
        [DisplayName("The seeded database makes northwind the head company of a group, and an application learns it by signing in")]
        public void Seed_NamesTheHeadCompany()
        {
            var companies = _services.GetRequiredService<ICompanyInfoService>();

            var head = companies.Get(Head)!;
            Assert.Equal((true, true), (head.IsInGroup, head.IsHeadCompany));
            var subsidiary = companies.Get(Subsidiary)!;
            Assert.Equal((true, false), (subsidiary.IsInGroup, subsidiary.IsHeadCompany));
        }

        [Fact]
        [DisplayName("The tenant check of a starting host accepts the seeded database")]
        public async Task StartupCheck_SeededDatabase_Passes()
        {
            var check = _services.GetServices<IHostedService>().Single(s => s.GetType().Name == "TenancyValidationService");

            Assert.Null(await Record.ExceptionAsync(() => check.StartAsync(CancellationToken.None)));
            Assert.Equal(1, ValueUtilities.CInt(_demo.Scalar("SELECT COUNT(*) FROM st_tenant") ?? 0));
        }

        [Theory]
        [InlineData(Head, NorthwindCredentials.UserId)]
        [InlineData(Subsidiary, NorthwindCredentials.UserId)]
        [InlineData(Head, NorthwindCredentials.ZhTwUserId)]
        [InlineData(Subsidiary, NorthwindCredentials.ZhTwUserId)]
        [InlineData(Head, NorthwindCredentials.ReadOnlyUserId)]
        [InlineData(Subsidiary, NorthwindCredentials.SubsidiaryUserId)]
        [DisplayName("An account signs in to its own company and to the ones it is granted, and lists orders there")]
        public void SignIn_OwnOrGrantedCompany_ListsOrders(string companyId, string userId)
        {
            var token = _demo.SignIn(companyId, userId);

            Assert.NotEmpty(_demo.List(token, "Order").Rows);
        }

        [Theory]
        [InlineData(Subsidiary, NorthwindCredentials.ReadOnlyUserId)]
        [InlineData(Head, NorthwindCredentials.SubsidiaryUserId)]
        [DisplayName("An account cannot sign in to a company of the group it is not granted")]
        public void SignIn_CompanyNotGranted_IsRefused(string companyId, string userId)
            => Assert.Throws<UserMessageException>(() => _demo.SignIn(companyId, userId));

        [Theory]
        [InlineData("Category")]
        [InlineData("Supplier")]
        [InlineData("Customer")]
        [InlineData("Shipper")]
        [InlineData("Product")]
        [InlineData("Department")]
        [InlineData("Employee")]
        [InlineData("Order")]
        [DisplayName("The same account sees only the rows of the company it signed in to")]
        public void List_EachCompany_ShowsItsOwnRowsOnly(string progId)
        {
            var head = Rows(_demo.List(_demo.SignIn(Head, NorthwindCredentials.UserId), progId));
            var subsidiary = Rows(_demo.List(_demo.SignIn(Subsidiary, NorthwindCredentials.UserId), progId));

            Assert.NotEmpty(head);
            Assert.NotEmpty(subsidiary);
            Assert.Empty(head.Intersect(subsidiary));
        }

        [Theory]
        [InlineData(Head, Subsidiary, "A-0001")]
        [InlineData(Subsidiary, Head, "10248")]
        [DisplayName("An order of the other company cannot be opened by its row id")]
        public void GetData_OrderOfTheOtherCompany_IsNotFound(string signedIn, string owner, string orderId)
        {
            var rowId = _demo.RowId(owner, "ft_order", orderId);
            Assert.NotEqual(Guid.Empty, rowId);
            var form = _demo.Form(_demo.SignIn(signedIn, NorthwindCredentials.UserId), "Order");

            DataSet? found = null;
            var refused = Record.Exception(() => found = form.GetData(new Polhem.Business.Form.GetDataArgs { RowId = rowId }).DataSet);

            Assert.True(found is null || found.Tables["Order"]!.Rows.Count == 0);
            Assert.True(refused is null or UserMessageException or ForbiddenException, refused?.ToString());
        }

        [Fact]
        [DisplayName("Seeding again adds no row to either company")]
        public void Seed_Repeated_AddsNothing()
        {
            var before = Counts();

            _demo.Seed();
            _demo.Seed();

            Assert.Equal(before, Counts());
        }

        [Fact]
        [DisplayName("A database of the single-company demo gets the subsidiary, and keeps its own rows, when it is seeded again")]
        public void Seed_SingleCompanyDatabase_AddsTheSubsidiaryOnly()
        {
            var before = Counts();
            string orders = OrderContent();
            RemoveSubsidiary();
            // The recorded upgrade describes today's definition; an earlier database holds the record of its own.
            _demo.Execute("DROP INDEX fk_ft_order_sys_insert_user_rowid");
            _demo.Execute("ALTER TABLE ft_order DROP COLUMN sys_insert_user_rowid");
            _demo.Execute("DELETE FROM st_table_upgrade");
            _demo.Execute("DROP TABLE st_tenant");
            _demo.Execute("ALTER TABLE st_company DROP COLUMN tenant_id");
            // Rows from before the company column existed carry an empty one.
            foreach (string table in new[] { "ft_customer", "ft_order", "ft_order_detail", "st_role", "st_role_grant" })
                _demo.Execute($"UPDATE {table} SET sys_company_id = ''");
            try
            {
                _demo.Seed();
                _demo.Seed();

                Assert.Equal(before, Counts());
                Assert.Equal(orders, OrderContent());
                var token = _demo.SignIn(Head, NorthwindCredentials.UserId);
                Assert.All(_demo.List(token, "Order").Rows.Cast<DataRow>(),
                    row => Assert.Equal(string.Empty, ValueUtilities.CStr(row["ref_insert_user_name"])));
                Assert.NotEmpty(_demo.List(_demo.SignIn(Subsidiary, NorthwindCredentials.UserId), "Order").Rows);
            }
            finally
            {
                // The database is shared with the other seed tests; seed the orders afresh, with their creators.
                _demo.Execute("DELETE FROM ft_order_detail");
                _demo.Execute("DELETE FROM ft_order");
                _demo.Seed();
            }
        }

        [Fact]
        [DisplayName("A grant someone disabled is not enabled again by seeding")]
        public void Seed_DisabledGrant_StaysDisabled()
        {
            var user = _demo.RowId(Head, "st_user", NorthwindCredentials.ZhTwUserId);
            _demo.Execute("UPDATE st_user_access SET enabled = {0} WHERE user_rowid = {1}", false, user);
            try
            {
                _demo.Seed();

                Assert.Throws<UserMessageException>(() => _demo.SignIn(Subsidiary, NorthwindCredentials.ZhTwUserId));
            }
            finally
            {
                _demo.Execute("UPDATE st_user_access SET enabled = {0} WHERE user_rowid = {1}", true, user);
            }
        }

        private void RemoveSubsidiary()
        {
            foreach (string table in s_companyTables)
                _demo.Execute($"DELETE FROM {table} WHERE sys_company_id = {{0}}", Subsidiary);
            _demo.Execute("DELETE FROM st_company WHERE sys_id = {0}", Subsidiary);
        }

        private Dictionary<string, int> Counts()
            => new[] { Head, Subsidiary }
                .SelectMany(company => s_companyTables.Select(table => (company, table)))
                .ToDictionary(key => $"{key.company}/{key.table}", key => ValueUtilities.CInt(_demo.Scalar(
                    $"SELECT COUNT(*) FROM {key.table} WHERE sys_company_id = {{0}}", key.company) ?? 0));

        private string OrderContent()
            => ValueUtilities.CStr(_demo.Scalar(
                "SELECT group_concat(sys_rowid || sys_id || total_amount) FROM (SELECT * FROM ft_order WHERE sys_company_id = {0} ORDER BY sys_no)",
                Head) ?? string.Empty);

        // Whole rows, because each company may give a row of its own the same code.
        private static string[] Rows(DataTable table)
            => [.. table.Rows.Cast<DataRow>().Select(row => string.Join('|', row.ItemArray))];
    }
}
