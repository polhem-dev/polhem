using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="ICompanyUserAccessRepository"/> over <c>st_user_access</c> of the head company's database and
    /// the roles in the companies' own.
    /// </summary>
    internal sealed class CompanyUserAccessRepository : RepositoryBase, ICompanyUserAccessRepository
    {
        private const string UserTable = GroupAccountGrants.UserTable;
        private const string AccessTable = GroupAccountGrants.AccessTable;
        private const string UserRowIdColumn = GroupAccountGrants.UserRowIdColumn;
        private const string EnabledColumn = GroupAccountGrants.EnabledColumn;
        private const string UserRoleTable = "st_user_role";
        private const string RoleTable = "st_role";
        private const string RoleIdColumn = "role_id";

        // Oracle takes at most 1,000 values in one list, and SQL Server 2,100 parameters in one statement.
        private const int MaxKeysPerStatement = 500;

        /// <summary>
        /// Initializes a new <see cref="CompanyUserAccessRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        /// <remarks>
        /// Declares no scope, like <see cref="CompanyUserRepository"/>: the grants are always in the head company's database, and
        /// the caller names the one of another company.
        /// </remarks>
        public CompanyUserAccessRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, null)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyGrantRow> ListGrants(string headCompanyId, Guid userRowId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(headCompanyId);
            if (userRowId == Guid.Empty || FindHead(headCompanyId) is not { } head) { return []; }

            var dbAccess = CreateDbAccess(head.DatabaseId);
            if (!GroupAccountGrants.IsHeadAccount(dbAccess, head.CompanyId, userRowId)) { return []; }
            return [.. ReadRows(dbAccess, AccessTable, UserRowIdColumn, userRowId, SysFields.CompanyId, EnabledColumn)
                .Select(row => new CompanyGrantRow(ValueUtilities.CStr(row[0]).Trim(), ValueUtilities.CBool(row[1])))
                .OrderBy(grant => grant.CompanyId, StringComparer.OrdinalIgnoreCase)];
        }

        /// <inheritdoc/>
        public CompanyGrantChange ChangeGrants(string headCompanyId, Guid userRowId,
            IReadOnlyCollection<CompanyDatabase> addedCompanies, IReadOnlyCollection<CompanyDatabase> removedCompanies)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(headCompanyId);
            ArgumentNullException.ThrowIfNull(addedCompanies);
            ArgumentNullException.ThrowIfNull(removedCompanies);
            var head = FindHead(headCompanyId) ?? throw NoGroup();
            if (addedCompanies.Concat(removedCompanies).Any(item => string.IsNullOrWhiteSpace(item.CompanyId)
                    || string.IsNullOrWhiteSpace(item.DatabaseId)
                    || string.Equals(item.CompanyId, head.CompanyId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("A grant names a company of the group other than the head company, and its database.", nameof(addedCompanies));
            }
            // WARNING: a grant to a company of another tenant would open nothing now, since sign-in checks the tenant again, but it
            // would once the company moved. One left behind can still be removed.
            if (addedCompanies.Count > 0)
            {
                var tenantCompanies = new CompanyRepository(Context, AccessToken, ProgId).GetTenantCompanies(head.CompanyId)
                    .Select(company => company.CompanyId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (addedCompanies.Any(item => !tenantCompanies.Contains(item.CompanyId)))
                    throw new ArgumentException("A grant names a company of the head company's tenant.", nameof(addedCompanies));
            }
            CompanyDatabase[] adding = [.. addedCompanies.DistinctBy(item => item.CompanyId, StringComparer.OrdinalIgnoreCase)];
            CompanyDatabase[] removing = [.. removedCompanies.DistinctBy(item => item.CompanyId, StringComparer.OrdinalIgnoreCase)];
            bool IsElsewhere(CompanyDatabase item) => !GroupAccountGrants.IsSameDatabase(item.DatabaseId, head.DatabaseId);

            // IMPORTANT: the companies in other databases are prepared before the transaction starts. Holding the lock while
            // another database is slow would block the head company's sign-ins, and nothing prepared gives a right.
            var prepared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (adding.Any(IsElsewhere))
            {
                if (!PrepareElsewhere(head, userRowId, [.. adding.Where(IsElsewhere)], prepared, out var taken))
                    return new CompanyGrantChange { AccountFound = taken.Count > 0, ConflictingCompanies = taken };
            }

            var dbType = TypeOf(head.DatabaseId);
            long? lockRow = GroupAccountGrants.ReadLockRow(CreateDbAccess(head.DatabaseId), dbType, head.CompanyId);

            using var connection = Context.ConnectionManager.CreateConnection(head.DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, dbType);
            GroupAccountGrants.Lock(dbAccess, dbType, lockRow, transaction);

            string? userId = ReadOwnedLoginId(dbAccess, dbType, head.CompanyId, userRowId, transaction);
            if (userId == null) { return new CompanyGrantChange(); }

            var granted = ReadGrantedCompanies(dbAccess, dbType, userRowId, transaction);
            CompanyDatabase[] added = [.. adding.Where(item => !granted.Contains(item.CompanyId))];
            string[] conflicts = [.. added.Where(item =>
                (!IsElsewhere(item) && GroupAccountGrants.IsOwnedLoginId(dbAccess, dbType, item.CompanyId, userId, transaction))
                || GroupAccountGrants.IsGrantedLoginId(dbAccess, dbType, head.CompanyId, item.CompanyId, userId, userRowId, transaction))
                .Select(item => item.CompanyId)];
            if (conflicts.Length > 0) { return new CompanyGrantChange { AccountFound = true, ConflictingCompanies = conflicts }; }
            if (added.Any(item => IsElsewhere(item) && !prepared.Contains(item.CompanyId)))
            {
                // Another call deleted the grant after it was seen, and may have left roles that nobody cleared for this one.
                throw new DBConcurrencyException("The grants of the account changed meanwhile; nothing was written.");
            }

            foreach (var item in removing)
            {
                DeleteRow(dbAccess, dbType, AccessTable, item.CompanyId, userRowId, transaction);
                if (!IsElsewhere(item)) { DeleteRow(dbAccess, dbType, UserRoleTable, item.CompanyId, userRowId, transaction); }
            }
            foreach (var item in added)
            {
                // A role assignment left from before the grant would give the account rights nobody handed out now.
                if (!IsElsewhere(item)) { DeleteRow(dbAccess, dbType, UserRoleTable, item.CompanyId, userRowId, transaction); }
                InsertGrant(dbAccess, dbType, item.CompanyId, userRowId, transaction);
            }
            transaction.Commit();
            bool takenBack = added.Length > 0 && TakeBackOutsideTenant(head, userRowId, added);
            string[] stored = [.. added.Select(item => item.CompanyId)];
            return new CompanyGrantChange
            {
                AccountFound = true,
                Added = takenBack ? [] : stored,
                TakenBack = takenBack ? stored : [],
                Removed = [.. removing.Select(item => item.CompanyId).Where(granted.Contains)],
                RolesToDelete = [.. removing.Where(IsElsewhere)],
            };
        }

        // WARNING: a company or the head company can leave the tenant while the grant is being stored. A grant left behind opens nothing, but
        // it would hold up every later change of the tenant, and count again once the company came back.
        private bool TakeBackOutsideTenant(CompanyDatabase head, Guid userRowId, CompanyDatabase[] added)
        {
            try
            {
                GroupAccountGrants.WaitForTenantChange(Context, head.CompanyId);
                // The head company being disabled meanwhile is no reason: its grants stay and wait for it.
                if (Array.TrueForAll(added, item => string.Equals(GroupAccountGrants.HeadForUniqueness(Context, item.CompanyId)?.CompanyId,
                    head.CompanyId, StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // Nobody can say whether the grants still hold, so they are taken back as well and the caller reports it.
            }

            foreach (var item in added)
                DeleteRow(CreateDbAccess(head.DatabaseId), TypeOf(head.DatabaseId), AccessTable, item.CompanyId, userRowId, null);
            return true;
        }

        /// <inheritdoc/>
        public void DeleteRoles(CompanyDatabase company, Guid userRowId)
        {
            ArgumentNullException.ThrowIfNull(company);
            if (GroupAccountGrants.HeadForUniqueness(Context, company.CompanyId) is { } head
                && string.Equals(company.CompanyId, head.CompanyId, StringComparison.OrdinalIgnoreCase)
                && GroupAccountGrants.IsHeadAccount(CreateDbAccess(head.DatabaseId), head.CompanyId, userRowId))
                throw new ArgumentException("The head company's own roles do not depend on a grant.", nameof(company));
            DeleteRow(CreateDbAccess(company.DatabaseId), TypeOf(company.DatabaseId), UserRoleTable, company.CompanyId, userRowId, null);
        }

        /// <inheritdoc/>
        public IReadOnlyList<GroupAccountRow> ListGroupAccounts(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            if (GroupAccountGrants.HeadOf(Context, companyId) is not { } head) { return []; }

            var headAccess = CreateDbAccess(head.DatabaseId);
            var grants = ReadRows(headAccess, AccessTable, SysFields.CompanyId, companyId, UserRowIdColumn, EnabledColumn)
                .ToDictionary(row => ValueUtilities.CGuid(row[0]), row => ValueUtilities.CBool(row[1]));
            // A grant counts only for an account of the head company.
            var accounts = ReadByKeys(headAccess, UserTable, SysFields.RowId, [.. grants.Keys.Cast<object>()],
                    SysFields.RowId, SysFields.CompanyId, SysFields.Id, SysFields.Name, EnabledColumn)
                .Select(row => new CompanyUserRow(
                    ValueUtilities.CGuid(row[0]),
                    ValueUtilities.CStr(row[1]).Trim(),
                    ValueUtilities.CStr(row[2]).Trim(),
                    ValueUtilities.CStr(row[3]).Trim(),
                    ValueUtilities.CBool(row[4])))
                .Where(account => string.Equals(account.OwnerCompanyId, head.CompanyId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(account => account.UserId, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (accounts.Count == 0) { return []; }

            // The grants may be in another database than the roles, so the two are matched here.
            var roles = ReadRoleNames(CreateDbAccess(databaseId), companyId);
            return [.. accounts.Select(account => new GroupAccountRow(account, grants[account.RowId], [.. roles[account.RowId]]))];
        }

        /// <inheritdoc/>
        public bool SetGrantEnabled(string companyId, Guid userRowId, bool enabled)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            var head = GroupAccountGrants.HeadOf(Context, companyId) ?? throw NoGroup();

            var dbType = TypeOf(head.DatabaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql = $"UPDATE {Q(AccessTable)} SET {Q(EnabledColumn)} = {{0}} " +
                         $"WHERE {Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND {Q(UserRowIdColumn)} = {{1}}";
            return CreateDbAccess(head.DatabaseId, companyId)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, enabled, userRowId)).RowsAffected > 0;
        }

        /// <summary>
        /// Readies the companies in other databases that have no grant yet: no account of theirs has the login id, no role is
        /// left from an earlier grant, and the account's projection is there.
        /// </summary>
        /// <param name="head">The head company.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="companies">The companies to add that are in other databases.</param>
        /// <param name="prepared">Receives the companies made ready.</param>
        /// <param name="conflicts">Receives the companies where the login id is taken.</param>
        /// <returns><c>false</c> when the head company does not own the account or a login id is taken; nothing was written then.</returns>
        private bool PrepareElsewhere(CompanyDatabase head, Guid userRowId, CompanyDatabase[] companies,
            HashSet<string> prepared, out IReadOnlyList<string> conflicts)
        {
            conflicts = [];
            var headAccess = CreateDbAccess(head.DatabaseId);
            var headType = TypeOf(head.DatabaseId);
            if (ReadOwnedLoginId(headAccess, headType, head.CompanyId, userRowId, null) is not { } userId) { return false; }

            var granted = ReadGrantedCompanies(headAccess, headType, userRowId, null);
            CompanyDatabase[] adding = [.. companies.Where(item => !granted.Contains(item.CompanyId))];
            conflicts = [.. adding.Where(item => GroupAccountGrants.IsOwnedLoginId(
                CreateDbAccess(item.DatabaseId), TypeOf(item.DatabaseId), item.CompanyId, userId, null)).Select(item => item.CompanyId)];
            if (conflicts.Count > 0) { return false; }

            var projection = new CompanyUserProjection(Context, AccessToken, ProgId);
            foreach (var item in adding)
            {
                DeleteRoles(item, userRowId);
                projection.Upsert(item, userRowId);
                prepared.Add(item.CompanyId);
            }
            return true;
        }

        private DatabaseType TypeOf(string databaseId) => Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;

        // The company named as the head company is checked and never believed: the answer is `null` unless it is enabled and leads
        // its own tenant.
        private CompanyDatabase? FindHead(string headCompanyId)
            => GroupAccountGrants.HeadOf(Context, headCompanyId) is { } head
               && string.Equals(head.CompanyId, headCompanyId, StringComparison.OrdinalIgnoreCase)
                ? head
                : null;

        private static InvalidOperationException NoGroup()
            => new("The company is in no group with an enabled head company, or does not lead it, so there are no account grants to change.");

        private static DbCommandResult Execute(DbAccess dbAccess, DbCommandSpec command, DbTransaction? transaction)
            => transaction is null ? dbAccess.Execute(command) : dbAccess.Execute(command, transaction);

        private static string? ReadOwnedLoginId(DbAccess dbAccess, DatabaseType dbType, string headCompanyId, Guid userRowId, DbTransaction? transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            var scalar = Execute(dbAccess, new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT {Q(SysFields.Id)} FROM {Q(UserTable)} WHERE {Q(SysFields.RowId)} = {{0}} AND {Q(SysFields.CompanyId)} = {{1}} " +
                $"AND {Q(ProtectedFields.Projection)} = {{2}}", userRowId, headCompanyId, false), transaction).Scalar;
            return scalar is null or DBNull ? null : ValueUtilities.CStr(scalar);
        }

        private static HashSet<string> ReadGrantedCompanies(DbAccess dbAccess, DatabaseType dbType, Guid userRowId, DbTransaction? transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            var table = Execute(dbAccess, new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q(SysFields.CompanyId)} FROM {Q(AccessTable)} WHERE {Q(UserRowIdColumn)} = {{0}}", userRowId), transaction).Table!;
            return new HashSet<string>(table.Rows.Cast<DataRow>().Select(row => ValueUtilities.CStr(row[0]).Trim()), StringComparer.OrdinalIgnoreCase);
        }

        // Both tables name the company and the account with the same columns.
        private static void DeleteRow(DbAccess dbAccess, DatabaseType dbType, string table, string companyId, Guid userRowId, DbTransaction? transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            Execute(dbAccess, new DbCommandSpec(DbCommandKind.NonQuery,
                $"DELETE FROM {Q(table)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND {Q(UserRowIdColumn)} = {{1}}", companyId, userRowId), transaction);
        }

        private static void InsertGrant(DbAccess dbAccess, DatabaseType dbType, string companyId, Guid userRowId, DbTransaction transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO {Q(AccessTable)} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(UserRowIdColumn)}, {Q(EnabledColumn)}) " +
                "VALUES ({0}, {1}, {2}, {3})", Guid.NewGuid(), companyId, userRowId, true), transaction);
        }

        private static ILookup<Guid, string> ReadRoleNames(DbAccess dbAccess, string companyId)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            var names = ReadRows(dbAccess, RoleTable, SysFields.CompanyId, companyId, SysFields.Id, SysFields.Name)
                .Select(row => (Id: ValueUtilities.CStr(row[0]).Trim(), Name: ValueUtilities.CStr(row[1]).Trim()))
                .ToLookup(role => role.Id, StringComparer.OrdinalIgnoreCase);
            // Some databases keep two roles whose ids differ only by case, so the exact id comes first.
            string NameOf(string roleId)
                => names[roleId].OrderByDescending(role => string.Equals(role.Id, roleId, StringComparison.Ordinal)).FirstOrDefault().Name is { Length: > 0 } name
                    ? name
                    : roleId;
            // The unique index of the table has every column of this query, so SQL Server does not go on to the rows.
            var assigned = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q(UserRowIdColumn)}, {Q(RoleIdColumn)} FROM {Q(UserRoleTable)} WHERE {Q(SysFields.CompanyId)} = {{0}}", companyId)).Table!;
            return assigned.Rows.Cast<DataRow>()
                .Select(row => (UserRowId: ValueUtilities.CGuid(row[0]), RoleId: ValueUtilities.CStr(row[1]).Trim()))
                .OrderBy(role => role.RoleId, StringComparer.OrdinalIgnoreCase)
                .ToLookup(role => role.UserRowId, role => NameOf(role.RoleId));
        }

        /// <summary>
        /// Reads the rows of a table that have a value in an indexed column.
        /// </summary>
        /// <param name="dbAccess">The database access.</param>
        /// <param name="table">The table.</param>
        /// <param name="indexedColumn">The first column of an index.</param>
        /// <param name="value">The value of that column.</param>
        /// <param name="columns">The columns to read.</param>
        /// <remarks>
        /// IMPORTANT: do not merge the two statements or join the table to another. SQL Server then reads the index and goes from each
        /// entry to its row, holding the entry while it waits for the row, and a delete locks the two in the opposite order, which
        /// is a deadlock. The first statement needs nothing but the index and the second nothing but the primary key.
        /// </remarks>
        private static List<DataRow> ReadRows(DbAccess dbAccess, string table, string indexedColumn, object value, params string[] columns)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            var numbers = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q(SysFields.No)} FROM {Q(table)} WHERE {Q(indexedColumn)} = {{0}}", value)).Table!;
            return ReadByKeys(dbAccess, table, SysFields.No, [.. numbers.Rows.Cast<DataRow>().Select(row => row[0])], columns);
        }

        private static List<DataRow> ReadByKeys(DbAccess dbAccess, string table, string keyColumn, object[] keys, params string[] columns)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            string select = $"SELECT {string.Join(", ", columns.Select(Q))} FROM {Q(table)} WHERE {Q(keyColumn)} IN ";
            return [.. keys.Chunk(MaxKeysPerStatement).SelectMany(chunk => dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"{select}({string.Join(", ", chunk.Select((_, index) => $"{{{index}}}"))})", chunk)).Table!.Rows.Cast<DataRow>())];
        }
    }
}
