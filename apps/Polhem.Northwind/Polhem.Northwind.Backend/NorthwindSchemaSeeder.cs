using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Polhem.Core.Data;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers;
using Polhem.Db.Schema;
using Polhem.Definition;
using Polhem.Definition.Storage;

namespace Polhem.Northwind.Backend;

/// <summary>
/// Process-once helper that materializes the demo's table schema from the
/// <c>TableSchema</c> definitions and seeds each table from a JSON file in <c>SeedData/</c>.
/// Idempotent: schema build is create-if-not-exists, each table is seeded only when empty,
/// and the deferred relation pass re-applies the same UPDATEs harmlessly.
/// </summary>
/// <remarks>
/// Relation columns in the seed JSON carry the <em>target's</em> <c>sys_id</c> (human
/// readable); the seeder resolves it to the target's <c>sys_rowid</c>. Forward relations are
/// resolved inline on insert (target already seeded). Circular relations — Department.manager
/// references an Employee while Employee.dept references a Department — are listed as deferred
/// and resolved in a second pass after every table is inserted. Table / column identifiers
/// come from in-repo definition / seed files (not user input); all values are parameters.
/// </remarks>
public static partial class NorthwindSchemaSeeder
{
    // Three categories, three database ids: framework cross-company tables in common, business
    // data (ft_* + the app's org tables) in company, the audit trail in log. All three resolve to
    // the same SQLite file in this single-company demo (see DatabaseSettings.xml) — the category
    // is what the framework routes on, so splitting them later is a change to that file alone.
    private const string CommonDatabaseId = "common";
    private const string CompanyDatabaseId = "company";

    // Key: when set, the table is topped up on every start instead of seeded once. A seed row whose key columns
    // match no stored row is inserted, so a row added to the seed file in a later version reaches a northwind.db
    // that an earlier version created. It also puts back a seeded row someone deleted from the demo database.
    private sealed record SeedTable(
        string Table,
        string File,
        Dictionary<string, string>? Forward = null,
        Dictionary<string, string>? Deferred = null,
        string[]? Key = null);

    /// <summary>
    /// Resource-path prefixes of the framework-owned table definitions inside
    /// <see cref="Defaults"/>. Shared with <see cref="NorthwindBackend"/>, which materialises the
    /// same sets into the demo's <c>Define</c> directory.
    /// </summary>
    public static readonly string[] FrameworkTableSchemaPrefixes =
    {
        "TableSchema/common/",
        "TableSchema/log/",
    };

    private const string CommonTableSchemaPrefix = "TableSchema/common/";

    private const string TableSchemaSuffix = ".TableSchema.xml";

    /// <summary>
    /// Names every common-database table the framework ships a definition for, derived from
    /// <see cref="Defaults.ListEmbedded"/> rather than a hand-written list.
    /// </summary>
    /// <remarks>
    /// These tables <em>are</em> registered in <c>DbCategorySettings</c> under the <c>common</c>
    /// category, so building them goes through the same category loop as every other table.
    /// This list is no longer what creates them; it is what checks the registration is complete.
    ///
    /// IMPORTANT: the check exists because a hand-maintained list is exactly what broke sign-in
    /// once already — two framework changes each added a common-table dependency to `Login`, the
    /// list was not updated, and the failure surfaced only as a generic API error at sign-in time.
    /// Moving the list into XML makes "add a table" pure configuration, but it does not make the
    /// list self-maintaining, so <see cref="VerifyCommonRegistration"/> compares the registered
    /// set against what the framework actually ships and fails startup on a gap.
    ///
    /// The trade-off is that tables this demo never uses — <c>st_define</c>, <c>st_api_key</c> —
    /// are created empty, because it keeps its definitions on disk and publishes no API key.
    /// A few unused empty tables in the demo SQLite file are a cheaper price than silently
    /// breaking every head the next time the framework reaches for a new table.
    /// </remarks>
    public static IReadOnlyList<string> GetFrameworkCommonTables()
    {
        return Defaults.ListEmbedded()
            .Where(rel => rel.StartsWith(CommonTableSchemaPrefix, StringComparison.Ordinal)
                && rel.EndsWith(TableSchemaSuffix, StringComparison.Ordinal))
            .Select(rel => rel[CommonTableSchemaPrefix.Length..^TableSchemaSuffix.Length])
            .ToArray();
    }

    // Insert order: a forward-relation target must precede its dependents.
    private static readonly SeedTable[] s_seeds =
    {
        new("ft_category", "Category.json"),
        new("ft_supplier", "Supplier.json"),
        new("ft_customer", "Customer.json"),
        new("ft_shipper", "Shipper.json"),
        new("ft_product", "Product.json",
            Forward: new() { ["supplier_rowid"] = "ft_supplier", ["category_rowid"] = "ft_category" }),
        // Department.manager_rowid -> Employee is circular, so it is deferred; Employee is
        // inserted next with dept_rowid resolved forward to the just-inserted departments.
        new("st_department", "Department.json", Deferred: new() { ["manager_rowid"] = "st_employee" }),
        new("st_employee", "Employee.json", Forward: new() { ["dept_rowid"] = "st_department" }),
        // Order header references three lookups; employee_rowid points at the framework
        // system table st_employee (a business table referencing a framework table). All
        // three targets are inserted above, so the relations resolve forward on insert.
        new("ft_order", "Order.json",
            Forward: new()
            {
                ["customer_rowid"] = "ft_customer",
                ["employee_rowid"] = "st_employee",
                ["shipper_rowid"] = "ft_shipper",
            }),
        // Detail rows resolve sys_master_rowid to the just-inserted order's sys_rowid via
        // the same forward mechanism (the seed carries the order's sys_id), and product_rowid
        // to the product. ft_order_detail has no sys_id of its own, which is fine — only the
        // deferred relation pass requires sys_id, and details declare no deferred relations.
        new("ft_order_detail", "OrderDetail.json",
            Forward: new() { ["sys_master_rowid"] = "ft_order", ["product_rowid"] = "ft_product" }),
        // Per-form audit rules. No relations of its own — sys_id is the progId it governs, and a
        // form with no row here inherits the deployment-wide switches in SystemSettings.xml.
        // The three seeded rows exist to make the mechanism visible: this demo has ChangeEnabled
        // on and AccessEnabled off, so Order and Customer demonstrate a rule turning reads ON
        // against that default, and Category demonstrates one turning changes OFF.
        new("st_audit_rule", "AuditRule.json"),
        // The permission models (Define/PermissionModels.xml), one per form: OrderClerk may do everything, OrderViewer
        // may only read Order, Category, Supplier, Customer, Shipper, Department and Employee, and each demo account
        // holds one of them. Enforcement is fail-closed, so
        // an account without a grant could not open the form at all, which is why these tables are topped up: a
        // grant added in a later version must reach an existing database. The user roles are seeded by SeedUserRoles,
        // because they name the account by its row id in the common database.
        new("st_role", "Role.json", Key: ["sys_id"]),
        new("st_role_grant", "RoleGrant.json", Key: ["role_id", "model_id", "action"]),
    };

    private sealed record DemoAccount(string UserId, string Password, string DisplayName, string Culture, string EmployeeId);

    // Every account sees the same company and data. The second exists so the zh-TW captions and
    // formats can be seen without editing the database, the third so the order commands it may not run
    // can be seen hidden.
    private static readonly DemoAccount[] s_accounts =
    {
        new(NorthwindCredentials.UserId, NorthwindCredentials.Password,
            NorthwindCredentials.DisplayName, NorthwindCredentials.Culture, "E001"),
        new(NorthwindCredentials.ZhTwUserId, NorthwindCredentials.ZhTwPassword,
            NorthwindCredentials.ZhTwDisplayName, NorthwindCredentials.ZhTwCulture, "E002"),
        new(NorthwindCredentials.ReadOnlyUserId, NorthwindCredentials.ReadOnlyPassword,
            NorthwindCredentials.ReadOnlyDisplayName, NorthwindCredentials.Culture, "E003"),
    };

    public static void EnsureSchemaAndSeed(
        IDefineAccess defineAccess, IDbConnectionManager connectionManager, IDbAccessFactory dbAccessFactory)
    {
        ArgumentNullException.ThrowIfNull(defineAccess);
        ArgumentNullException.ThrowIfNull(connectionManager);
        ArgumentNullException.ThrowIfNull(dbAccessFactory);

        VerifyCommonRegistration(defineAccess);
        EnsureSchema(defineAccess, connectionManager);
        var commonDbAccess = dbAccessFactory.Create(CommonDatabaseId);
        SeedCommon(commonDbAccess);

        // The rest of the seed data is business data, so it lands in the company database.
        var dbAccess = dbAccessFactory.Create(CompanyDatabaseId);
        var seedDir = Path.Combine(AppContext.BaseDirectory, "SeedData");

        foreach (var seed in s_seeds)
            InsertRows(dbAccess, connectionManager, seed, seedDir, GetFieldTypes(defineAccess, seed.Table));
        SeedUserRoles(commonDbAccess, dbAccess, seedDir);

        ConvergeSqliteDates(dbAccess, connectionManager, defineAccess);

        foreach (var seed in s_seeds.Where(s => s.Deferred is not null))
            ApplyDeferredRelations(dbAccess, seed, seedDir);

        ClearDanglingParents(dbAccess);

        foreach (var seed in s_seeds)
            StampCompany(dbAccess, seed.Table);

        LinkToRole(dbAccess, "st_role_grant");
        LinkToRole(dbAccess, "st_user_role");

        foreach (var account in s_accounts)
            LinkEmployee(commonDbAccess, dbAccess, account);

        VerifyTablesExist(defineAccess, connectionManager);
    }

    /// <summary>
    /// Fails startup when the <c>common</c> category does not register every common table the
    /// framework ships a definition for, naming the ones that are missing.
    /// </summary>
    /// <remarks>
    /// Registering tables in <c>DbCategorySettings</c> is what makes "add a table" pure
    /// configuration, but a hand-written list does not notice when the framework grows a new
    /// dependency. This check is the part that does notice: it compares the registered set against
    /// <see cref="GetFrameworkCommonTables"/>, which is derived from the embedded defaults rather
    /// than typed out. The failure it prevents is specific and has happened — a framework change
    /// added a common-table dependency to sign-in, nothing here was updated, and the only symptom
    /// was a generic API error at login.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The common category is missing or incomplete.</exception>
    private static void VerifyCommonRegistration(IDefineAccess defineAccess)
    {
        var settings = defineAccess.GetDbCategorySettings();
        var registered = settings.Categories?
            .Where(c => string.Equals(c.Id, CommonDatabaseId, StringComparison.Ordinal))
            .SelectMany(c => c.Tables?.Select(t => t.TableName) ?? Enumerable.Empty<string>())
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var missing = GetFrameworkCommonTables()
            .Where(table => !registered.Contains(table))
            .ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "Northwind startup aborted: DbCategorySettings.xml does not register these framework " +
                "common tables under the \"common\" category — " + string.Join(", ", missing) +
                ". Add a TableItem for each; the framework reaches for them directly and the failure " +
                "would otherwise surface only as a generic API error at sign-in.");
        }
    }

    /// <summary>
    /// Seeds the common-database rows sign-in depends on: the demo accounts, the demo company, and
    /// the grants that let each account enter it.
    /// </summary>
    /// <remarks>
    /// All three are required for the demo to reach a usable session, and they are required
    /// <em>together</em>: <c>EnterCompany</c> reads the company row, then the grant row, and treats
    /// a miss on either as the same refusal. Seeding one without the other produces a sign-in that
    /// succeeds and a company that cannot be entered.
    /// <para>
    /// Accounts and grants are checked one by one rather than by "is the table empty", so an
    /// existing <c>northwind.db</c> picks up an account added later without being deleted.
    /// </para>
    /// </remarks>
    private static void SeedCommon(DbAccess dbAccess)
    {
        foreach (var account in s_accounts)
            SeedDemoUser(dbAccess, account);
        SeedDemoCompany(dbAccess);
        foreach (var account in s_accounts)
            SeedCompanyAccess(dbAccess, account.UserId);
    }

    /// <summary>
    /// Seeds one demo account into <c>st_user</c> so sign-in runs the framework's own
    /// <c>st_user</c> authentication rather than an application-supplied credential check.
    /// </summary>
    /// <remarks>
    /// The hash is computed here rather than stored as a literal: a literal would silently stop
    /// matching the first time the hashing parameters change, and the symptom would be a correct
    /// password that no longer signs in.
    /// <para>
    /// The row also carries <c>time_zone</c> and <c>culture</c>, which is what makes the session
    /// take its locale from the user rather than from the deployment defaults.
    /// </para>
    /// </remarks>
    private static void SeedDemoUser(DbAccess dbAccess, DemoAccount account)
    {
        if (ResolveRowId(dbAccess, "st_user", account.UserId) != Guid.Empty) { return; }

        const string sql =
            "INSERT INTO st_user (sys_rowid, sys_id, sys_name, password, email, note, time_zone, culture, deployment_admin) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8})";

        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
            Guid.NewGuid(),
            account.UserId,
            account.DisplayName,
            PasswordHasher.HashPassword(account.Password),
            string.Empty,
            string.Empty,
            NorthwindCredentials.TimeZone,
            account.Culture,
            false));
    }

    /// <summary>
    /// Seeds the single demo company into <c>st_company</c>, which is what lets the session enter a
    /// company through the framework's own <c>EnterCompany</c> rather than an application shortcut.
    /// </summary>
    /// <remarks>
    /// <c>customize_id</c> is the column the tenant customization layer hangs on: the binder copies
    /// it onto the session, and every definition lookup then consults
    /// <c>Customize/{customize_id}/</c> first. Leaving it empty short-circuits the whole layer with
    /// no error anywhere, so the demo's customized order layout would simply stop being used.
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
    private static void SeedDemoCompany(DbAccess dbAccess)
    {
        var countSpec = new DbCommandSpec(DbCommandKind.Scalar, "SELECT COUNT(*) FROM st_company");
        if (Convert.ToInt32(dbAccess.Execute(countSpec).Scalar, CultureInfo.InvariantCulture) > 0)
        {
            // A northwind.db seeded before the demo company carried a default currency still has an
            // empty one, and saving an order would then fail when the amount is rounded. Converge it
            // here rather than asking the visitor to delete the database.
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_company SET default_currency = {0} WHERE sys_id = {1} AND default_currency = ''",
                NorthwindCredentials.DefaultCurrency,
                NorthwindCredentials.CompanyId));
            // Company ids are stored lowercase. A northwind.db seeded before that holds NORTHWIND, which
            // SQLite's NOCASE columns still match, so this rewrites it to the stored form in place.
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_company SET sys_id = {0} WHERE sys_id = {0}",
                NorthwindCredentials.CompanyId));
            return;
        }

        const string sql =
            "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, customize_id, " +
            "number_formats_xml, default_currency, cash_rounding_xml, allowed_currencies_xml, enabled) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9})";

        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
            Guid.NewGuid(),
            NorthwindCredentials.CompanyId,
            NorthwindCredentials.CompanyName,
            NorthwindCredentials.CompanyDatabaseId,
            NorthwindCredentials.CustomizeId,
            string.Empty,
            NorthwindCredentials.DefaultCurrency,
            string.Empty,
            string.Empty,
            true));
    }

    /// <summary>
    /// Grants one demo account access to the demo company by seeding the <c>st_user_company</c>
    /// row that <c>EnterCompany</c> checks.
    /// </summary>
    /// <remarks>
    /// The grant is stored as row ids, so both sides are resolved from their business ids first.
    /// A missing target aborts startup rather than skipping the row: without this grant sign-in
    /// still succeeds and every company-scoped form then fails, which is a long way from the cause.
    /// </remarks>
    /// <param name="dbAccess">The common database.</param>
    /// <param name="userId">The account's business id.</param>
    /// <exception cref="InvalidOperationException">The user or company row could not be resolved.</exception>
    private static void SeedCompanyAccess(DbAccess dbAccess, string userId)
    {
        var userRowId = ResolveRowId(dbAccess, "st_user", userId);
        var companyRowId = ResolveRowId(dbAccess, "st_company", NorthwindCredentials.CompanyId);
        if (userRowId == Guid.Empty || companyRowId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Northwind startup aborted: could not resolve the rows behind the company grant — " +
                $"st_user '{userId}' and st_company '{NorthwindCredentials.CompanyId}' " +
                "must both exist before st_user_company is seeded. Delete northwind.db to reseed from scratch.");
        }

        var countSpec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT COUNT(*) FROM st_user_company WHERE user_rowid = {0} AND company_rowid = {1}",
            userRowId, companyRowId);
        if (Convert.ToInt32(dbAccess.Execute(countSpec).Scalar, CultureInfo.InvariantCulture) > 0) { return; }

        const string sql =
            "INSERT INTO st_user_company (sys_rowid, user_rowid, company_rowid) VALUES ({0}, {1}, {2})";

        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
            Guid.NewGuid(), userRowId, companyRowId));
    }

    /// <summary>
    /// Links a demo account to its employee (<c>st_employee.user_rowid</c>), so a query condition of "me" on an
    /// order's salesperson finds the account's own orders.
    /// </summary>
    /// <remarks>
    /// Each account has a different employee. The link is written only when the account has no employee yet and the
    /// employee's <c>user_rowid</c> names no existing user, so a link someone changed in the demo database stays as
    /// they left it, and an existing <c>northwind.db</c> picks the links up without being deleted. An employee without
    /// a user does not hold an empty id: the column is <c>NOT NULL</c>, and its SQLite default is a random id. Every
    /// demo grant has the <c>All</c> record scope, so the link changes what "me" means and nothing the accounts can see.
    /// </remarks>
    /// <param name="commonDbAccess">The common database, which holds the accounts.</param>
    /// <param name="companyDbAccess">The company database, which holds the employees.</param>
    /// <param name="account">The demo account.</param>
    private static void LinkEmployee(DbAccess commonDbAccess, DbAccess companyDbAccess, DemoAccount account)
    {
        var userRowId = ResolveRowId(commonDbAccess, "st_user", account.UserId);
        if (userRowId == Guid.Empty) { return; }
        if (Count(companyDbAccess, "SELECT COUNT(*) FROM st_employee WHERE user_rowid = {0}", userRowId) > 0) { return; }

        var current = ToGuid(companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT user_rowid FROM st_employee WHERE sys_id = {0}", account.EmployeeId)).Scalar);
        if (current != Guid.Empty && Count(commonDbAccess, "SELECT COUNT(*) FROM st_user WHERE sys_rowid = {0}", current) > 0)
            return;

        companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
            "UPDATE st_employee SET user_rowid = {0} WHERE sys_id = {1}", userRowId, account.EmployeeId));
    }

    /// <summary>
    /// Sets a department's <c>parent_rowid</c> to the empty GUID when it names no department, so every top-level
    /// department reads as having no parent.
    /// </summary>
    /// <remarks>
    /// The seed gives no department a parent and leaves the column out. On a database created before schema format 2
    /// the column's SQLite default was a random id, so each department pointed at a parent that does not exist.
    /// The department tree already treats such a row as a root, but the form shows an empty parent that saves the
    /// random id back, and a filter on "no parent" misses it. A parent that names a real department is kept.
    /// </remarks>
    /// <param name="dbAccess">The company database, which holds the departments.</param>
    private static void ClearDanglingParents(DbAccess dbAccess)
    {
        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
            "UPDATE st_department SET parent_rowid = {0} WHERE parent_rowid <> {0} AND NOT EXISTS " +
            "(SELECT 1 FROM st_department p WHERE p.sys_rowid = st_department.parent_rowid)", Guid.Empty));
    }

    private static int Count(DbAccess dbAccess, string sql, params object[] values)
        => Convert.ToInt32(dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values)).Scalar, CultureInfo.InvariantCulture);

    /// <summary>
    /// Fails startup when any table this seeder was meant to create is absent, naming the ones
    /// that are missing.
    /// </summary>
    /// <remarks>
    /// The point is to convert a silent failure into a loud one. A table that is expected but
    /// missing does not announce itself: nothing breaks until some request happens to touch it,
    /// and by then the symptom is a generic API error a long way from the cause. Checking at
    /// startup means the demo either comes up usable or refuses to come up at all.
    /// </remarks>
    /// <exception cref="InvalidOperationException">One or more expected tables are missing.</exception>
    private static void VerifyTablesExist(IDefineAccess defineAccess, IDbConnectionManager connectionManager)
    {
        var expected = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        var settings = defineAccess.GetDbCategorySettings();
        if (settings.Categories != null)
        {
            foreach (var category in settings.Categories.Where(c => c.Tables != null))
            {
                if (!expected.TryGetValue(category.Id, out var names))
                {
                    names = new List<string>();
                    expected[category.Id] = names;
                }
                names.AddRange(category.Tables!.Select(t => t.TableName));
            }
        }

        var missing = new List<string>();
        foreach (var (databaseId, tables) in expected)
        {
            var connectionInfo = connectionManager.GetConnectionInfo(databaseId);
            var provider = DbDialectRegistry.Get(connectionInfo.DatabaseType)
                .CreateTableSchemaProvider(databaseId, connectionManager);

            // GetTableSchema returns null for a table that does not exist, so absence is an
            // ordinary result here rather than a provider exception to catch.
            missing.AddRange(tables
                .Where(table => provider.GetTableSchema(table) == null)
                .Select(table => $"{databaseId}.{table}"));
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "Northwind startup aborted: the following tables were expected but do not exist — " +
                string.Join(", ", missing) +
                ". Delete northwind.db to rebuild the schema from scratch; if a table still fails " +
                "to appear, its TableSchema definition is missing or failed to build.");
        }
    }

    private static void EnsureSchema(IDefineAccess defineAccess, IDbConnectionManager connectionManager)
    {
        // Build every table registered in DbCategorySettings, so adding a new table is pure XML
        // (a TableSchema file + a DbCategorySettings entry) — no edit here. This is what makes
        // the README's "add a Region form in 30 minutes, zero code" walkthrough honest. Each
        // category's id names both the target database and the TableSchema/<id>/ folder.
        var settings = defineAccess.GetDbCategorySettings();
        if (settings.Categories != null)
        {
            foreach (var category in settings.Categories)
            {
                if (category.Tables == null) { continue; }
                var builder = new TableSchemaBuilder(category.Id, defineAccess, connectionManager);
                foreach (var table in category.Tables)
                {
                    // st_company.sys_id narrowed to the company id's width. A northwind.db built before keeps
                    // the wider column, and an upgrade refuses a narrowing unless asked; the demo company's id
                    // fits it, which is what `db upgrade` checks before it allows the same narrowing.
                    var options = string.Equals(table.TableName, "st_company", StringComparison.OrdinalIgnoreCase)
                        ? new UpgradeOptions { AllowColumnNarrowing = true }
                        : null;
                    builder.Execute(category.Id, table.TableName, options);
                }
            }
        }

    }

    /// <summary>
    /// Seeds one table from its JSON file, inside a single transaction.
    /// </summary>
    /// <remarks>
    /// The transaction spans the whole table because that is the granularity the idempotence gate
    /// works at: the gate skips the table when it already holds any row, so a partial insert is
    /// permanent — the next startup sees a non-empty table, skips it, and the missing rows never
    /// arrive. Nothing reports it either, because neither the gate nor the insert loop notices that
    /// the row count disagrees with the seed file.
    /// <para>
    /// That is not hypothetical: <c>ft_order_detail</c> was found holding 11 of its 12 seed rows,
    /// which left order 10252's total short by the missing line (2026-09-01).
    /// </para>
    /// </remarks>
    private static void InsertRows(
        DbAccess dbAccess, IDbConnectionManager connectionManager, SeedTable seed, string seedDir,
        Dictionary<string, FieldDbType> fieldTypes)
    {
        if (seed.Key is null)
        {
            var countSpec = new DbCommandSpec(DbCommandKind.Scalar, $"SELECT COUNT(*) FROM {seed.Table}");
            if (Convert.ToInt32(dbAccess.Execute(countSpec).Scalar, CultureInfo.InvariantCulture) > 0) return;
        }

        using var connection = connectionManager.CreateConnection(CompanyDatabaseId);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        foreach (var row in ReadRows(seedDir, seed.File))
        {
            if (seed.Key is not null && RowExists(dbAccess, seed, row, fieldTypes, transaction)) continue;

            var columns = new List<string> { "sys_rowid", SysFields.CompanyId };
            var values = new List<object> { Guid.NewGuid(), NorthwindCredentials.CompanyId };

            foreach (var pair in row)
            {
                // Deferred columns are written in the second pass once their target exists.
                if (seed.Deferred?.ContainsKey(pair.Key) == true) continue;

                var raw = pair.Value.GetString() ?? string.Empty;
                object value;
                if (seed.Forward is not null && seed.Forward.TryGetValue(pair.Key, out var target))
                    value = ResolveRowId(dbAccess, target, raw, transaction);
                else if (!TryConvertSeedValue(fieldTypes, pair.Key, raw, out value))
                    continue;

                columns.Add(pair.Key);
                values.Add(value);
            }

            var placeholders = string.Join(",", Enumerable.Range(0, values.Count).Select(i => $"{{{i}}}"));
            var sql = $"INSERT INTO {seed.Table} ({string.Join(",", columns)}) VALUES ({placeholders})";
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values.ToArray()), transaction);
        }

        transaction.Commit();
    }

    /// <summary>
    /// Gives each demo account the roles <c>UserRole.json</c> lists, when it does not hold them yet.
    /// </summary>
    /// <remarks>
    /// The seed file names the account by its login id; <c>st_user_role</c> stores the account's row id, read from the
    /// common database, because a login id is unique only within its owner company. An account the common database
    /// does not have is skipped. Like the role tables above, the table is topped up on every start, so a role added
    /// to the seed file in a later version reaches an existing database.
    /// </remarks>
    /// <param name="commonDbAccess">The common database, which holds the accounts.</param>
    /// <param name="companyDbAccess">The company database, which holds the user roles.</param>
    /// <param name="seedDir">The folder of the seed files.</param>
    private static void SeedUserRoles(DbAccess commonDbAccess, DbAccess companyDbAccess, string seedDir)
    {
        foreach (var row in ReadRows(seedDir, "UserRole.json"))
        {
            var userRowId = ResolveRowId(commonDbAccess, "st_user", row["user_id"].GetString());
            var roleId = row["role_id"].GetString() ?? string.Empty;
            if (userRowId == Guid.Empty || roleId.Length == 0) { continue; }
            if (Count(companyDbAccess,
                    $"SELECT COUNT(*) FROM st_user_role WHERE {SysFields.CompanyId} = {{0}} AND user_rowid = {{1}} AND role_id = {{2}}",
                    NorthwindCredentials.CompanyId, userRowId, roleId) > 0)
            {
                continue;
            }

            companyDbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO st_user_role (sys_rowid, {SysFields.CompanyId}, user_rowid, role_id) VALUES ({{0}}, {{1}}, {{2}}, {{3}})",
                Guid.NewGuid(), NorthwindCredentials.CompanyId, userRowId, roleId));
        }
    }

    /// <summary>
    /// Gives every row of a seeded company table that carries no company the demo company.
    /// </summary>
    /// <remarks>
    /// The form repository reads only the rows of the session's company, so a row without one is
    /// invisible. Rows inserted above carry the company already; this is for a <c>northwind.db</c>
    /// seeded before the column existed, whose rows the schema upgrade gave the column's empty default
    /// (<c>NULL</c> on Oracle). The demo has one company, so every such row is its row.
    /// </remarks>
    private static void StampCompany(DbAccess dbAccess, string table)
    {
        var sql = $"UPDATE {table} SET {SysFields.CompanyId} = {{0}} " +
                  $"WHERE {SysFields.CompanyId} IS NULL OR {SysFields.CompanyId} = ''";
        dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, NorthwindCredentials.CompanyId));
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

    // Whether a stored row matches the seed row on every key column, read inside the insert transaction so the
    // rows this pass has already inserted count too.
    private static bool RowExists(DbAccess dbAccess, SeedTable seed, Dictionary<string, JsonElement> row,
        Dictionary<string, FieldDbType> fieldTypes, DbTransaction transaction)
    {
        var where = string.Join(" AND ", seed.Key!.Select((column, i) => $"{column} = {{{i}}}"));
        var values = seed.Key!.Select(column =>
        {
            var raw = row.TryGetValue(column, out var element) ? element.GetString() ?? string.Empty : string.Empty;
            return TryConvertSeedValue(fieldTypes, column, raw, out var value) ? value : raw;
        }).ToArray();
        var spec = new DbCommandSpec(DbCommandKind.Scalar, $"SELECT COUNT(*) FROM {seed.Table} WHERE {where}", values);
        return Convert.ToInt32(dbAccess.Execute(spec, transaction).Scalar, CultureInfo.InvariantCulture) > 0;
    }

    private static void ApplyDeferredRelations(DbAccess dbAccess, SeedTable seed, string seedDir)
    {
        foreach (var row in ReadRows(seedDir, seed.File))
        {
            if (!row.TryGetValue("sys_id", out var keyElement)) continue;
            var key = keyElement.GetString();
            if (string.IsNullOrEmpty(key)) continue;

            foreach (var (column, target) in seed.Deferred!)
            {
                if (!row.TryGetValue(column, out var refElement)) continue;
                var rowId = ResolveRowId(dbAccess, target, refElement.GetString());
                if (rowId == Guid.Empty) continue;

                var sql = $"UPDATE {seed.Table} SET {column} = {{0}} WHERE sys_id = {{1}}";
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, rowId, key));
            }
        }
    }

    /// <summary>
    /// Resolves a target row's <c>sys_rowid</c> from its <c>sys_id</c>.
    /// </summary>
    /// <param name="dbAccess">The database accessor.</param>
    /// <param name="targetTable">The table holding the target row.</param>
    /// <param name="sysId">The target's business id, as carried by the seed file.</param>
    /// <param name="transaction">
    /// The insert transaction when called from <see cref="InsertRows"/>; the lookup must run inside
    /// it, or it reads through a second connection that cannot see the uncommitted rows.
    /// Null from the deferred pass, which runs after every table is committed.
    /// </param>
    private static Guid ResolveRowId(
        DbAccess dbAccess, string targetTable, string? sysId, DbTransaction? transaction = null)
    {
        if (string.IsNullOrEmpty(sysId)) return Guid.Empty;
        var spec = new DbCommandSpec(DbCommandKind.Scalar, $"SELECT sys_rowid FROM {targetTable} WHERE sys_id = {{0}}", sysId);
        var result = transaction is null ? dbAccess.Execute(spec) : dbAccess.Execute(spec, transaction);
        return ToGuid(result.Scalar);
    }

    private static List<Dictionary<string, JsonElement>> ReadRows(string seedDir, string file)
        => JsonSerializer.Deserialize<List<Dictionary<string, JsonElement>>>(
               File.ReadAllText(Path.Combine(seedDir, file)))
           ?? new List<Dictionary<string, JsonElement>>();

    private static Guid ToGuid(object? value) => value switch
    {
        Guid g => g,
        string s when Guid.TryParse(s, out var g) => g,
        byte[] { Length: 16 } b => new Guid(b),
        _ => Guid.Empty,
    };
}
