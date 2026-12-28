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
    /// Default <see cref="ICompanyUserProjection"/> over <c>st_user</c> of the head company's database and of the others.
    /// </summary>
    internal sealed class CompanyUserProjection : RepositoryBase, ICompanyUserProjection
    {
        private const string UserTable = GroupAccountGrants.UserTable;
        private const string EnabledColumn = GroupAccountGrants.EnabledColumn;
        private const int MaxAttempts = 3;

        /// <summary>
        /// Initializes a new <see cref="CompanyUserProjection"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        /// <remarks>Declares no scope: the caller names the database written to.</remarks>
        public CompanyUserProjection(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, null)
        {
        }

        /// <inheritdoc/>
        public bool Upsert(CompanyDatabase company, Guid userRowId) => WriteOne(company, userRowId, addMissing: true);

        /// <inheritdoc/>
        public bool Refresh(CompanyDatabase company, Guid userRowId) => WriteOne(company, userRowId, addMissing: false);

        /// <inheritdoc/>
        public int Rebuild(CompanyDatabase company)
        {
            ArgumentNullException.ThrowIfNull(company);
            ArgumentException.ThrowIfNullOrWhiteSpace(company.DatabaseId);
            if (GroupAccountGrants.HeadOf(Context, company.CompanyId) is not { } head || GroupAccountGrants.IsSameDatabase(head.DatabaseId, company.DatabaseId)) { return 0; }

            var accounts = ReadAccounts(head, null).ToDictionary(account => account.RowId);
            var granted = ReadGranted(head, company.CompanyId);

            var dbType = TypeOf(company.DatabaseId);
            using var connection = Context.ConnectionManager.CreateConnection(company.DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, dbType);
            var stored = ReadStored(dbAccess, dbType, transaction, null);
            var targets = accounts.Values.Where(account => stored.ContainsKey(account.RowId) || granted.Contains(account.RowId)).ToList();
            // A granted account's row id can be held by a row that is no projection, which the read above leaves out.
            foreach (var account in targets.Where(account => !stored.ContainsKey(account.RowId)).ToList())
            {
                if (ReadStored(dbAccess, dbType, transaction, account.RowId).GetValueOrDefault(account.RowId) is { } other) { stored[account.RowId] = other; }
            }
            foreach (var row in targets.Select(account => stored.GetValueOrDefault(account.RowId)).OfType<StoredRow>())
                RequireProjection(row, company.DatabaseId);

            // The login ids that are wrong give way first, or two projections that hold each other's could not be put right.
            foreach (var account in targets.Where(account => stored.TryGetValue(account.RowId, out var row)
                && !string.Equals(row.Account.UserId, account.UserId, StringComparison.Ordinal)))
            {
                ReleaseUserId(dbAccess, dbType, transaction, SysFields.RowId, account.RowId, null);
            }
            int written = 0;
            foreach (var account in targets.Where(account => !Matches(stored.GetValueOrDefault(account.RowId), account, head.CompanyId)))
            {
                Write(dbAccess, dbType, transaction, head.CompanyId, account, stored.ContainsKey(account.RowId));
                written++;
            }
            transaction.Commit();
            return written;
        }

        private bool WriteOne(CompanyDatabase company, Guid userRowId, bool addMissing)
        {
            ArgumentNullException.ThrowIfNull(company);
            ArgumentException.ThrowIfNullOrWhiteSpace(company.DatabaseId);
            string databaseId = company.DatabaseId;
            if (userRowId == Guid.Empty || GroupAccountGrants.HeadOf(Context, company.CompanyId) is not { } head
                || GroupAccountGrants.IsSameDatabase(head.DatabaseId, databaseId)
                || ReadAccounts(head, userRowId).SingleOrDefault() is not { } account)
            {
                return false;
            }

            var dbType = TypeOf(databaseId);
            for (int attempt = 1; ; attempt++)
            {
                // Read outside the `try`, so a database that does not answer fails at once instead of at every attempt.
                var row = ReadStored(CreateDbAccess(databaseId), dbType, null, account.RowId).GetValueOrDefault(account.RowId);
                if (row is null ? !addMissing : Matches(row, account, head.CompanyId)) { return false; }
                if (row is not null) { RequireProjection(row, databaseId); }
                try
                {
                    WriteOne(databaseId, dbType, head.CompanyId, account, row is not null);
                    return true;
                }
                catch (DbException) when (addMissing && attempt < MaxAttempts)
                {
                    // Another call may be adding the same row, such as the grant of the account to a second company in the
                    // database. The next attempt finds it, or writes it when the two calls only got in each other's way.
                }
            }
        }

        private void WriteOne(string databaseId, DatabaseType dbType, string headCompanyId, HeadAccount account, bool exists)
        {
            using var connection = Context.ConnectionManager.CreateConnection(databaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            Write(new DbAccess(connection, dbType), dbType, transaction, headCompanyId, account, exists);
            transaction.Commit();
        }

        private List<HeadAccount> ReadAccounts(CompanyDatabase head, Guid? userRowId)
        {
            var dbType = TypeOf(head.DatabaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql = $"SELECT {Q(SysFields.RowId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q(EnabledColumn)} FROM {Q(UserTable)} " +
                         $"WHERE {Q(SysFields.CompanyId)} = {{0}} AND {Q(ProtectedFields.Projection)} = {{1}}";
            var command = userRowId is { } rowId
                ? new DbCommandSpec(DbCommandKind.DataTable, sql + $" AND {Q(SysFields.RowId)} = {{2}}", head.CompanyId, false, rowId)
                : new DbCommandSpec(DbCommandKind.DataTable, sql, head.CompanyId, false);
            return [.. CreateDbAccess(head.DatabaseId).Execute(command).Table!.Rows.Cast<DataRow>().Select(ReadAccount)];
        }

        private HashSet<Guid> ReadGranted(CompanyDatabase head, string companyId)
        {
            var dbType = TypeOf(head.DatabaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            var table = CreateDbAccess(head.DatabaseId).Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q(GroupAccountGrants.UserRowIdColumn)} FROM {Q(GroupAccountGrants.AccessTable)} WHERE {Q(SysFields.CompanyId)} = {{0}}",
                companyId)).Table!;
            return [.. table.Rows.Cast<DataRow>().Select(row => ValueUtilities.CGuid(row[0]))];
        }

        // Without a row id it reads the projections and nothing else, so a company's own accounts stay out of it.
        private static Dictionary<Guid, StoredRow> ReadStored(DbAccess dbAccess, DatabaseType dbType, DbTransaction? transaction, Guid? userRowId)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql = $"SELECT {Q(SysFields.RowId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q(EnabledColumn)}, {Q(SysFields.CompanyId)}, " +
                         $"{Q(ProtectedFields.Projection)}, {Q(ProtectedFields.Password)} FROM {Q(UserTable)} WHERE ";
            var command = userRowId is { } rowId
                ? new DbCommandSpec(DbCommandKind.DataTable, sql + $"{Q(SysFields.RowId)} = {{0}}", rowId)
                : new DbCommandSpec(DbCommandKind.DataTable, sql + $"{Q(ProtectedFields.Projection)} = {{0}}", true);
            var table = (transaction is null ? dbAccess.Execute(command) : dbAccess.Execute(command, transaction)).Table!;
            return table.Rows.Cast<DataRow>().Select(row => new StoredRow(ReadAccount(row), ValueUtilities.CStr(row[4]).Trim(),
                ValueUtilities.CBool(row[5]), !string.IsNullOrWhiteSpace(ValueUtilities.CStr(row[6])))).ToDictionary(row => row.Account.RowId);
        }

        private static HeadAccount ReadAccount(DataRow row)
            => new(ValueUtilities.CGuid(row[0]), ValueUtilities.CStr(row[1]), ValueUtilities.CStr(row[2]), ValueUtilities.CBool(row[3]));

        private static bool Matches(StoredRow? row, HeadAccount account, string headCompanyId)
            => row is { IsProjection: true, HasPassword: false } && row.Account == account
               && string.Equals(row.CompanyId, headCompanyId, StringComparison.Ordinal);

        // WARNING: a row that is no projection is an account that signs in, for instance when two database items lead to one
        // database. Turning it into a copy would erase its password.
        private static void RequireProjection(StoredRow row, string databaseId)
        {
            if (!row.IsProjection)
            {
                throw new InvalidOperationException(
                    $"The database '{databaseId}' holds an account of its own with the row id '{row.Account.RowId}' of an account of the " +
                    "head company, so no projection is written over it. Check that the database is not the head company's under another id. " +
                    "If it was made from a copy of that database, turn the head company's accounts in it into copies first.");
            }
        }

        private static void Write(DbAccess dbAccess, DatabaseType dbType, DbTransaction transaction, string headCompanyId, HeadAccount account, bool exists)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            // A projection of an account the head company no longer has can still hold the login id.
            ReleaseUserId(dbAccess, dbType, transaction, SysFields.Id, account.UserId, (headCompanyId, account.RowId));
            if (!exists)
            {
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"INSERT INTO {Q(UserTable)} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, " +
                    $"{Q(ProtectedFields.Password)}, {Q("email")}, {Q("note")}, {Q("time_zone")}, {Q("culture")}, {Q(EnabledColumn)}, {Q(ProtectedFields.Projection)}) " +
                    "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9}, {10})",
                    account.RowId, headCompanyId, account.UserId, account.UserName,
                    string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, account.Enabled, true), transaction);
                return;
            }
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(UserTable)} SET {Q(SysFields.CompanyId)} = {{0}}, {Q(SysFields.Id)} = {{1}}, {Q(SysFields.Name)} = {{2}}, " +
                $"{Q(EnabledColumn)} = {{3}}, {Q(ProtectedFields.Password)} = {{4}} " +
                $"WHERE {Q(SysFields.RowId)} = {{5}} AND {Q(ProtectedFields.Projection)} = {{6}}",
                headCompanyId, account.UserId, account.UserName, account.Enabled, string.Empty, account.RowId, true), transaction);
        }

        // Gives a projection a login id no account has, which leaves its name in place.
        private static void ReleaseUserId(DbAccess dbAccess, DatabaseType dbType, DbTransaction transaction, string keyColumn, object key,
            (string CompanyId, Guid ExceptRowId)? holder)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string where = $"{Q(ProtectedFields.Projection)} = {{1}} AND {Q(keyColumn)} = {{2}}" +
                (holder is null ? string.Empty : $" AND {Q(SysFields.CompanyId)} = {{3}} AND {Q(SysFields.RowId)} <> {{4}}");
            object[] values = holder is { } other
                ? ["~" + Guid.NewGuid().ToString("N")[..19], true, key, other.CompanyId, other.ExceptRowId]
                : ["~" + Guid.NewGuid().ToString("N")[..19], true, key];
            // NOTE: MySQL locks the gap an UPDATE without a match looked at, and two calls that then insert there deadlock.
            string held = $"SELECT {Q(SysFields.Id)} FROM {Q(UserTable)} WHERE {Q(SysFields.Id)} <> {{0}} AND {where}";
            if (dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, held, values), transaction).Table!.Rows.Count == 0) { return; }
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, $"UPDATE {Q(UserTable)} SET {Q(SysFields.Id)} = {{0}} WHERE {where}", values), transaction);
        }

        private DatabaseType TypeOf(string databaseId) => Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;

        private sealed record HeadAccount(Guid RowId, string UserId, string UserName, bool Enabled);

        private sealed record StoredRow(HeadAccount Account, string CompanyId, bool IsProjection, bool HasPassword);
    }
}
