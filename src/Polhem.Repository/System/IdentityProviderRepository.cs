using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="IIdentityProviderRepository"/> over <c>st_identity_provider</c>.
    /// </summary>
    internal sealed class IdentityProviderRepository : RepositoryBase, IIdentityProviderRepository
    {
        private const string TableName = "st_identity_provider";

        /// <summary>
        /// Initializes a new instance of the <see cref="IdentityProviderRepository"/> class.
        /// </summary>
        /// <param name="ctx">The repository execution context.</param>
        /// <param name="accessToken">The caller's access token.</param>
        /// <param name="progId">The program identifier; not used by this repository.</param>
        public IdentityProviderRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<IdentityProviderInfo> GetAll()
        {
            string sql = $"SELECT {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q("kind")}, {Q("issuer")}, {Q("client_id")}, " +
                         $"{Q(ProtectedFields.ClientSecret)}, {Q("client_authentication")}, {Q("enabled")} " +
                         $"FROM {Q(TableName)} ORDER BY {Q(SysFields.Id)}";
            var table = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;
            return [.. table.Rows.Cast<DataRow>().Select(row => new IdentityProviderInfo
            {
                ProviderId = ValueUtilities.CStr(row[0]).Trim(),
                ProviderName = ValueUtilities.CStr(row[1]).Trim(),
                Kind = (IdentityProviderKind)ValueUtilities.CInt(row[2]),
                Issuer = ValueUtilities.CStr(row[3]),
                ClientId = ValueUtilities.CStr(row[4]),
                ProtectedClientSecret = ValueUtilities.CStr(row[5]),
                ClientAuthentication = (IdentityProviderClientAuthentication)ValueUtilities.CInt(row[6]),
                Enabled = ValueUtilities.CBool(row[7]),
            })];
        }

        /// <inheritdoc/>
        public void Insert(IdentityProviderInfo provider)
        {
            ArgumentNullException.ThrowIfNull(provider);
            string sql = $"INSERT INTO {Q(TableName)} ({Q(SysFields.RowId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q("kind")}, " +
                         $"{Q("issuer")}, {Q("client_id")}, {Q(ProtectedFields.ClientSecret)}, {Q("client_authentication")}, " +
                         $"{Q("enabled")}, {Q("sys_insert_time")}) " +
                         "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9})";
            WriteAndAnnounce(new DbCommandSpec(DbCommandKind.NonQuery, sql, Guid.NewGuid(), provider.ProviderId,
                provider.ProviderName, (int)provider.Kind, provider.Issuer, provider.ClientId, provider.ProtectedClientSecret,
                (int)provider.ClientAuthentication, provider.Enabled, DateTime.UtcNow));
        }

        /// <inheritdoc/>
        public bool Update(IdentityProviderInfo provider, IdentityProviderInfo replaced)
        {
            ArgumentNullException.ThrowIfNull(provider);
            ArgumentNullException.ThrowIfNull(replaced);
            string sql = $"UPDATE {Q(TableName)} SET {Q(SysFields.Name)} = {{0}}, {Q("kind")} = {{1}}, {Q("issuer")} = {{2}}, " +
                         $"{Q("client_id")} = {{3}}, {Q(ProtectedFields.ClientSecret)} = {{4}}, {Q("client_authentication")} = {{5}} " +
                         $"WHERE {Q(SysFields.Id)} = {{6}} AND {Q("issuer")} = {{7}} " +
                         $"AND {Q("client_id")} = {{8}} AND {Q(ProtectedFields.ClientSecret)} = {{9}}";
            return WriteAndAnnounce(new DbCommandSpec(DbCommandKind.NonQuery, sql, provider.ProviderName, (int)provider.Kind,
                provider.Issuer, provider.ClientId, provider.ProtectedClientSecret, (int)provider.ClientAuthentication,
                provider.ProviderId, replaced.Issuer, replaced.ClientId, replaced.ProtectedClientSecret));
        }

        /// <inheritdoc/>
        public bool SetEnabled(string providerId, bool enabled)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
            string sql = $"UPDATE {Q(TableName)} SET {Q("enabled")} = {{0}} WHERE {Q(SysFields.Id)} = {{1}}";
            return WriteAndAnnounce(new DbCommandSpec(DbCommandKind.NonQuery, sql, enabled, providerId));
        }

        // The key `IdentityProviderCache` derives for the operators' providers.
        internal static readonly string NotifyKey = nameof(IdentityProviderSet) + ":" + IdentityProviderSet.OperatorScope;

        private DatabaseType DatabaseType => Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;

        private string Q(string identifier) => DatabaseType.QuoteIdentifier(identifier);

        private bool WriteAndAnnounce(DbCommandSpec command)
        {
            var dbType = DatabaseType;
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using DbTransaction transaction = connection.BeginTransaction();
            if (new DbAccess(connection, dbType).Execute(command, transaction).RowsAffected == 0) { return false; }

            Context.CacheNotify?.Touch(NotifyKey, transaction, dbType);
            transaction.Commit();
            return true;
        }
    }
}
