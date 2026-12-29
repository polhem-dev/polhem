using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Definition;

namespace Polhem.Northwind.Backend;

/// <summary>
/// The demo's company group: its companies, its accounts, which company an account may enter besides its own, and the
/// roles it holds there.
/// </summary>
public static partial class NorthwindSchemaSeeder
{
    private const string AccountTable = "st_user";

    // SeedFolder: the folder under SeedData that holds the company's own files; empty for the files at its root.
    private sealed record DemoCompany(string Id, string Name, string CustomizeId, string SeedFolder);

    // The head company comes first; `SeedTenant` names it in the tenant row (`st_tenant.head_company_id`).
    private static readonly DemoCompany[] s_companies =
    {
        new(NorthwindCredentials.CompanyId, NorthwindCredentials.CompanyName, NorthwindCredentials.CustomizeId, string.Empty),
        new(NorthwindCredentials.SubsidiaryCompanyId, NorthwindCredentials.SubsidiaryCompanyName, string.Empty, "nwasia"),
    };

    private sealed record DemoAccount(
        string CompanyId, string UserId, string Password, string DisplayName, string Culture, string EmployeeId);

    // The first three belong to the head company and see the same data there. The second exists so the zh-TW captions
    // and formats can be seen without editing the database, the third so the order commands it may not run can be seen
    // hidden. The fourth belongs to the subsidiary and can enter nothing else.
    private static readonly DemoAccount[] s_accounts =
    {
        new(NorthwindCredentials.CompanyId, NorthwindCredentials.UserId, NorthwindCredentials.Password,
            NorthwindCredentials.DisplayName, NorthwindCredentials.Culture, "E001"),
        new(NorthwindCredentials.CompanyId, NorthwindCredentials.ZhTwUserId, NorthwindCredentials.ZhTwPassword,
            NorthwindCredentials.ZhTwDisplayName, NorthwindCredentials.ZhTwCulture, "E002"),
        new(NorthwindCredentials.CompanyId, NorthwindCredentials.ReadOnlyUserId, NorthwindCredentials.ReadOnlyPassword,
            NorthwindCredentials.ReadOnlyDisplayName, NorthwindCredentials.Culture, "E003"),
        new(NorthwindCredentials.SubsidiaryCompanyId, NorthwindCredentials.SubsidiaryUserId, NorthwindCredentials.SubsidiaryPassword,
            NorthwindCredentials.SubsidiaryDisplayName, NorthwindCredentials.Culture, "A001"),
    };

    private sealed record CompanyGrant(string UserId, string CompanyId);

    // The read-only account is left out on purpose, so there is an account of the head company that cannot enter the
    // subsidiary.
    private static readonly CompanyGrant[] s_companyGrants =
    {
        new(NorthwindCredentials.UserId, NorthwindCredentials.SubsidiaryCompanyId),
        new(NorthwindCredentials.ZhTwUserId, NorthwindCredentials.SubsidiaryCompanyId),
    };

    /// <summary>Gets the login ids of the accounts the seeder writes.</summary>
    public static IReadOnlyList<string> AccountIds { get; } = [.. s_accounts.Select(account => account.UserId)];

    /// <summary>
    /// Seeds one demo account into the company database's <c>st_user</c>, owned by its company, so sign-in runs
    /// the framework's own authentication rather than an application-supplied credential check.
    /// </summary>
    /// <remarks>
    /// The hash is computed here rather than stored as a literal: a literal would silently stop
    /// matching the first time the hashing parameters change, and the symptom would be a correct
    /// password that no longer signs in.
    /// <para>
    /// The row also carries <c>time_zone</c> and <c>culture</c>, which is what makes the session
    /// take its locale from the user rather than from the deployment defaults. Accounts are checked one by one, so
    /// an existing <c>northwind.db</c> picks up an account added later without being deleted.
    /// </para>
    /// </remarks>
    private static void SeedDemoUser(DbAccess dbAccess, DemoAccount account)
    {
        if (ResolveUserRowId(dbAccess, account.CompanyId, account.UserId) != Guid.Empty) { return; }

        const string sql =
            "INSERT INTO st_user (sys_rowid, sys_company_id, sys_id, sys_name, password, email, note, time_zone, " +
            "culture, enabled, is_projection) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9}, {10})";

        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
            Guid.NewGuid(),
            account.CompanyId,
            account.UserId,
            account.DisplayName,
            PasswordHasher.HashPassword(account.Password),
            string.Empty,
            string.Empty,
            NorthwindCredentials.TimeZone,
            account.Culture,
            true,
            false));
    }

    // A login id is unique only within its owner company, so the account is looked up by both.
    private static Guid ResolveUserRowId(DbAccess dbAccess, string companyId, string? userId)
    {
        if (string.IsNullOrEmpty(userId)) return Guid.Empty;
        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            $"SELECT sys_rowid FROM st_user WHERE {SysFields.CompanyId} = {{0}} AND sys_id = {{1}}",
            companyId, userId);
        return ToGuid(dbAccess.Execute(spec).Scalar);
    }

    /// <summary>
    /// Seeds one demo company into <c>st_company</c> when it is missing, which is what lets the demo accounts sign in to
    /// it through the framework's own <c>Login</c> rather than an application shortcut.
    /// </summary>
    /// <remarks>
    /// <c>customize_id</c> is the column the tenant customization layer hangs on: the binder copies
    /// it onto the session, and every definition lookup then consults
    /// <c>Customize/{customize_id}/</c> first. Leaving it empty short-circuits the whole layer with
    /// no error anywhere, so the head company's customized order layout would simply stop being used. The
    /// subsidiary has none, so it shows the packaged layout.
    /// <para>
    /// The three XML columns are given explicit empty strings rather than left out. They are
    /// <c>DbType="Text"</c>, and MySQL does not allow a DEFAULT on TEXT — the framework therefore
    /// emits no default for them, and a hand-written INSERT that omits them fails on that provider.
    /// </para>
    /// <para>
    /// <c>default_currency</c> carries <see cref="NorthwindCredentials.DefaultCurrency"/>, because a
    /// company must have one. An existing database seeded before that rule is converged in place.
    /// </para>
    /// </remarks>
    private static void SeedCompany(DbAccess dbAccess, DemoCompany company)
    {
        if (Count(dbAccess, "SELECT COUNT(*) FROM st_company WHERE sys_id = {0}", company.Id) > 0)
        {
            // A northwind.db seeded before the demo company carried a default currency still has an
            // empty one, and saving an order would then fail when the amount is rounded. Converge it
            // here rather than asking the visitor to delete the database.
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_company SET default_currency = {0} WHERE sys_id = {1} AND default_currency = ''",
                NorthwindCredentials.DefaultCurrency,
                company.Id));
            // Company ids are stored lowercase. A northwind.db seeded before that holds NORTHWIND, which
            // SQLite's NOCASE columns still match, so this rewrites it to the stored form in place.
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_company SET sys_id = {0} WHERE sys_id = {0}",
                company.Id));
            return;
        }

        const string sql =
            "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, customize_id, " +
            "number_formats_xml, default_currency, cash_rounding_xml, allowed_currencies_xml, enabled) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9})";

        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
            Guid.NewGuid(),
            company.Id,
            company.Name,
            NorthwindCredentials.CompanyDatabaseId,
            company.CustomizeId,
            string.Empty,
            NorthwindCredentials.DefaultCurrency,
            string.Empty,
            string.Empty,
            true));
    }

    /// <summary>
    /// Puts the demo companies into the deployment's only tenant and names the head company there, which makes them a group.
    /// </summary>
    /// <remarks>
    /// A tenant <c>db upgrade</c> added is taken as it is, and what an operator changed stays: only a company without a
    /// tenant and a tenant without a head company are filled in. A northwind.db from before there were tenants gets them here.
    /// </remarks>
    private static void SeedTenant(DbAccess dbAccess)
    {
        if (Count(dbAccess, "SELECT COUNT(*) FROM st_tenant") == 0)
        {
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "INSERT INTO st_tenant (sys_rowid, sys_id, sys_name, head_company_id, sys_insert_time) VALUES ({0}, {1}, {2}, {3}, {4})",
                Guid.NewGuid(), "default", "Default", string.Empty, DateTime.UtcNow));
        }
        foreach (var company in s_companies)
        {
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_company SET tenant_id = (SELECT MIN(sys_id) FROM st_tenant) WHERE sys_id = {0} AND tenant_id = ''",
                company.Id));
        }
        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
            "UPDATE st_tenant SET head_company_id = {0} WHERE head_company_id = '' " +
            "AND sys_id = (SELECT tenant_id FROM st_company WHERE sys_id = {0})",
            NorthwindCredentials.CompanyId));
    }

    // The company that owns a seeded account; `companyId` for a login id the seeder does not write.
    private static string OwnerCompanyId(string userId, string companyId)
        => s_accounts.FirstOrDefault(account => account.UserId == userId)?.CompanyId ?? companyId;

    /// <summary>
    /// Lets an account of the head company enter another company of the group, when it has no grant there yet.
    /// </summary>
    /// <remarks>
    /// The grant only opens the company; what the account may do there comes from the roles it holds in that company
    /// (<see cref="SeedUserRoles"/>). A grant someone disabled stays disabled.
    /// </remarks>
    /// <param name="companyDbAccess">The company database, which holds the accounts and their grants.</param>
    /// <param name="grant">The account and the company it may enter.</param>
    private static void GrantCompany(DbAccess companyDbAccess, CompanyGrant grant)
    {
        var userRowId = ResolveUserRowId(companyDbAccess, NorthwindCredentials.CompanyId, grant.UserId);
        if (userRowId == Guid.Empty) { return; }
        if (Count(companyDbAccess,
                $"SELECT COUNT(*) FROM st_user_access WHERE {SysFields.CompanyId} = {{0}} AND user_rowid = {{1}}",
                grant.CompanyId, userRowId) > 0)
        {
            return;
        }

        companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
            $"INSERT INTO st_user_access (sys_rowid, {SysFields.CompanyId}, user_rowid, enabled, sys_insert_time) " +
            "VALUES ({0}, {1}, {2}, {3}, {4})",
            Guid.NewGuid(), grant.CompanyId, userRowId, true, DateTime.UtcNow));
    }

    /// <summary>
    /// Gives the accounts the company's <c>UserRole.json</c> lists their roles in that company, when they do not hold
    /// them yet.
    /// </summary>
    /// <remarks>
    /// The seed file names the account by its login id; <c>st_user_role</c> stores the account's row id, because a
    /// login id is unique only within its owner company. The file may list an account granted from the head company:
    /// roles belong to the company that is entered, not to the one that owns the account. Like the role tables above,
    /// the table is topped up on every start, so a role added to the seed file in a later version reaches an existing
    /// database.
    /// </remarks>
    /// <param name="companyDbAccess">The company database, which holds the accounts and the user roles.</param>
    /// <param name="companyId">The company the roles are held in.</param>
    /// <param name="seedDir">The folder of the company's seed files.</param>
    private static void SeedUserRoles(DbAccess companyDbAccess, string companyId, string seedDir)
    {
        foreach (var row in ReadRows(seedDir, "UserRole.json"))
        {
            var userRowId = ResolveRowId(companyDbAccess, companyId, AccountTable, row["user_id"].GetString());
            var roleId = row["role_id"].GetString() ?? string.Empty;
            if (userRowId == Guid.Empty || roleId.Length == 0) { continue; }
            if (Count(companyDbAccess,
                    $"SELECT COUNT(*) FROM st_user_role WHERE {SysFields.CompanyId} = {{0}} AND user_rowid = {{1}} AND role_id = {{2}}",
                    companyId, userRowId, roleId) > 0)
            {
                continue;
            }

            companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO st_user_role (sys_rowid, {SysFields.CompanyId}, user_rowid, role_id) VALUES ({{0}}, {{1}}, {{2}}, {{3}})",
                Guid.NewGuid(), companyId, userRowId, roleId));
        }
    }

    /// <summary>
    /// Links a demo account to its employee (<c>st_employee.user_rowid</c>), so a query condition of "me" on an
    /// order's salesperson finds the account's own orders.
    /// </summary>
    /// <remarks>
    /// Each account has a different employee, in the company that owns the account. The link is written only when the
    /// account has no employee there yet and the employee's <c>user_rowid</c> names no existing user, so a link
    /// someone changed in the demo database stays as they left it, and an existing <c>northwind.db</c> picks the links up without being deleted. An employee without
    /// a user does not hold an empty id: the column is <c>NOT NULL</c>, and its SQLite default is a random id. Every
    /// demo grant has the <c>All</c> record scope, so the link changes what "me" means and nothing the accounts can see.
    /// </remarks>
    /// <param name="companyDbAccess">The company database, which holds the accounts and the employees.</param>
    /// <param name="account">The demo account.</param>
    private static void LinkEmployee(DbAccess companyDbAccess, DemoAccount account)
    {
        var userRowId = ResolveUserRowId(companyDbAccess, account.CompanyId, account.UserId);
        if (userRowId == Guid.Empty) { return; }
        if (Count(companyDbAccess,
                $"SELECT COUNT(*) FROM st_employee WHERE {SysFields.CompanyId} = {{0}} AND user_rowid = {{1}}",
                account.CompanyId, userRowId) > 0)
        {
            return;
        }

        var current = ToGuid(companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
            $"SELECT user_rowid FROM st_employee WHERE {SysFields.CompanyId} = {{0}} AND sys_id = {{1}}",
            account.CompanyId, account.EmployeeId)).Scalar);
        if (current != Guid.Empty && Count(companyDbAccess, "SELECT COUNT(*) FROM st_user WHERE sys_rowid = {0}", current) > 0)
            return;

        companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
            $"UPDATE st_employee SET user_rowid = {{0}} WHERE {SysFields.CompanyId} = {{1}} AND sys_id = {{2}}",
            userRowId, account.CompanyId, account.EmployeeId));
    }

    /// <summary>
    /// Links each grant or user role that is not linked to a role yet to the role it names, so the Role form reads it.
    /// </summary>
    /// <remarks>
    /// The seed files name the role by <c>role_id</c> only. Rows inserted on this start and rows of a
    /// <c>northwind.db</c> seeded before the link column existed are both linked here, after they have their company;
    /// a linked row is left alone. A deployment gets the same from the framework's database upgrade.
    /// </remarks>
    private static void LinkToRole(DbAccess dbAccess, string table)
    {
        var match = $"FROM st_role m WHERE m.{SysFields.CompanyId} = {table}.{SysFields.CompanyId} AND m.{SysFields.Id} = {table}.role_id";
        var sql = $"UPDATE {table} SET {SysFields.MasterRowId} = (SELECT m.{SysFields.RowId} {match}) " +
                  $"WHERE NOT EXISTS (SELECT 1 FROM st_role l WHERE l.{SysFields.RowId} = {table}.{SysFields.MasterRowId}) " +
                  $"AND EXISTS (SELECT 1 {match})";
        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql));
    }
}
