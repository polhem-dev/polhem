using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="IOperatorIdentityRepository"/> over <c>st_operator_identity</c>.
    /// </summary>
    internal sealed class OperatorIdentityRepository : RepositoryBase, IOperatorIdentityRepository
    {
        private const string TableName = "st_operator_identity";
        private const string OperatorColumn = "operator_rowid";

        /// <summary>
        /// Initializes a new instance of the <see cref="OperatorIdentityRepository"/> class.
        /// </summary>
        /// <param name="ctx">The repository execution context.</param>
        /// <param name="accessToken">The caller's access token.</param>
        /// <param name="progId">The program identifier; not used by this repository.</param>
        public OperatorIdentityRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public OperatorIdentityRow? Find(string issuer, string subject)
            => Select("identity_key", ComputeIdentityKey(issuer, subject)).FirstOrDefault();

        /// <inheritdoc/>
        public IReadOnlyList<OperatorIdentityRow> GetByOperator(Guid operatorRowId)
            => operatorRowId == Guid.Empty ? [] : Select(OperatorColumn, operatorRowId);

        /// <inheritdoc/>
        public int CountByIssuer(string issuer)
        {
            string normalized = IdentityProviderInfo.NormalizeIssuer(issuer);
            string sql = $"SELECT COUNT(*) FROM {Q(TableName)} WHERE {Q("issuer")} = {{0}} OR {Q("issuer")} = {{1}}";
            return ValueUtilities.CInt(CreateDbAccess().Execute(
                new DbCommandSpec(DbCommandKind.Scalar, sql, normalized, normalized + "/")).Scalar!);
        }

        /// <inheritdoc/>
        public OperatorIdentityRow Link(Guid operatorRowId, string issuer, string subject, string displayName)
        {
            if (operatorRowId == Guid.Empty)
                throw new ArgumentException("An operator account is required.", nameof(operatorRowId));
            if (Find(issuer, subject) is { } existing) { return existing; }

            var now = DateTime.UtcNow;
            string sql = $"INSERT INTO {Q(TableName)} ({Q(SysFields.RowId)}, {Q(OperatorColumn)}, {Q("issuer")}, {Q("subject")}, " +
                         $"{Q("identity_key")}, {Q("display_name")}, {Q("sys_insert_time")}, {Q("last_login_time")}) " +
                         "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7})";
            try
            {
                CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, Guid.NewGuid(), operatorRowId, issuer,
                    subject, ComputeIdentityKey(issuer, subject), displayName ?? string.Empty, now, now));
            }
            catch (DbException)
            {
                // Two links of one identity at once: the unique index lets one in, and the other reads it back below.
                if (Find(issuer, subject) is { } other) { return other; }
                throw;
            }
            return Find(issuer, subject)
                ?? throw new InvalidOperationException("The linked identity was removed while it was being linked.");
        }

        /// <inheritdoc/>
        public bool RecordLogin(Guid rowId)
        {
            string sql = $"UPDATE {Q(TableName)} SET {Q("last_login_time")} = {{0}} WHERE {Q(SysFields.RowId)} = {{1}}";
            return Execute(sql, DateTime.UtcNow, rowId) > 0;
        }

        /// <inheritdoc/>
        public bool Unlink(Guid operatorRowId, Guid rowId)
        {
            string sql = $"DELETE FROM {Q(TableName)} WHERE {Q(OperatorColumn)} = {{0}} AND {Q(SysFields.RowId)} = {{1}}";
            return Execute(sql, operatorRowId, rowId) > 0;
        }

        /// <inheritdoc/>
        public int UnlinkAll(Guid operatorRowId)
            => Execute($"DELETE FROM {Q(TableName)} WHERE {Q(OperatorColumn)} = {{0}}", operatorRowId);

        /// <summary>
        /// Computes the key an identity is found by: the SHA-256 of its issuer and subject.
        /// </summary>
        /// <param name="issuer">The issuer the token names.</param>
        /// <param name="subject">The subject the token names.</param>
        /// <remarks>
        /// IMPORTANT: looking the two columns up directly would go by the database's collation, and one that ignores case
        /// would take one person for another. The length of the issuer leads, so no other pair spells the same text.
        /// </remarks>
        internal static string ComputeIdentityKey(string issuer, string subject)
        {
            ArgumentException.ThrowIfNullOrEmpty(issuer);
            ArgumentException.ThrowIfNullOrEmpty(subject);
            string text = string.Create(CultureInfo.InvariantCulture, $"{issuer.Length}:{issuer}{subject}");
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        }

        private DatabaseType DatabaseType => Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;

        private string Q(string identifier) => DatabaseType.QuoteIdentifier(identifier);

        private int Execute(string sql, params object[] values)
            => CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values)).RowsAffected;

        private List<OperatorIdentityRow> Select(string column, object value)
        {
            string sql = $"SELECT {Q(SysFields.RowId)}, {Q(OperatorColumn)}, {Q("issuer")}, {Q("display_name")}, " +
                         $"{Q("sys_insert_time")}, {Q("last_login_time")} FROM {Q(TableName)} " +
                         $"WHERE {Q(column)} = {{0}} ORDER BY {Q("sys_no")}";
            var table = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, value)).Table!;
            return [.. table.Rows.Cast<DataRow>().Select(row => new OperatorIdentityRow(
                ValueUtilities.CGuid(row[0]),
                ValueUtilities.CGuid(row[1]),
                ValueUtilities.CStr(row[2]),
                ValueUtilities.CStr(row[3]),
                ValueUtilities.CDateTime(row[4]) ?? DateTime.MinValue,
                ValueUtilities.CDateTime(row[5]) ?? DateTime.MinValue))];
        }
    }
}
