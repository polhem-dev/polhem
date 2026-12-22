using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Business.AuditLog;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Fakes;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Logging;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;
using Microsoft.Extensions.Logging;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Audit trail of deployment-level operations (<see cref="SystemBusinessObject.CreateApiKey"/>): written to the
    /// change axis, and never logging the key's secret segment or hash.
    /// </summary>
    /// <remarks>
    /// These BOs use <c>DbScope.Common</c>, and the test fixture binds <c>common</c> to SQL Server,
    /// so the gate must be <c>SQLServer</c>. When it was marked <c>SQLite</c>, skipping depended on
    /// <c>POLHEM_TEST_CONNSTR_SQLITE</c> while the test actually ran against SQL Server.
    /// </remarks>
    public class SystemBusinessObjectDeploymentAuditTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectDeploymentAuditTests(SharedDbFixture fx) { _fx = fx; }

        private IDbConnectionManager ConnectionManager => _fx.GetRequiredService<IDbConnectionManager>();

        /// <summary>
        /// Creates a BO whose audit writer is replaced by a capturing fake.
        /// </summary>
        /// <param name="writer">The captured audit entries.</param>
        /// <param name="enabled">The global audit switch.</param>
        /// <param name="changeEnabled">The data change category switch. Deployment-level operations deliberately ignore it.</param>
        private SystemBusinessObject CreateBo(out CapturingAuditLogWriter writer,
            bool enabled = true, bool changeEnabled = true)
        {
            writer = new CapturingAuditLogWriter();
            return CreateBo(writer, loggers: null, enabled, changeEnabled);
        }

        /// <summary>
        /// Creates a BO with the audit writer and logger supplied by the caller.
        /// </summary>
        private SystemBusinessObject CreateBo(IAuditLogWriter writer, ILoggerFactory? loggers,
            bool enabled = true, bool changeEnabled = true)
        {
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(AuditLogOptions), new AuditLogOptions { Enabled = enabled, ChangeEnabled = changeEnabled }),
                (typeof(IAuditLogWriter), writer),
                (typeof(ILoggerFactory), loggers));
            return new SystemBusinessObject(ctx, Guid.Empty, SysProgIds.System, isLocalCall: true);
        }

        private static ChangeAuditEntry SingleChange(CapturingAuditLogWriter writer)
        {
            var entry = Assert.Single(writer.Entries);
            return Assert.IsType<ChangeAuditEntry>(entry);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey leaves an audit entry, and neither the plaintext secret nor the hash is logged")]
        public void CreateApiKey_WritesAuditWithoutSecretOrHash()
        {
            string sysId = "audit-" + Guid.NewGuid().ToString("N");
            try
            {
                var bo = CreateBo(out var writer);

                var result = bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "Audited app" });

                var entry = SingleChange(writer);
                Assert.Equal(SysProgIds.System, entry.ProgId);
                Assert.Equal("st_api_key", entry.ChangeTableName);
                Assert.Equal(ChangeKind.Insert, entry.ChangeKind);
                Assert.Equal(sysId, entry.RowKey);
                Assert.Equal("System.CreateApiKey", entry.Source);

                var fields = ChangeDiffGramReader.Read(entry.ChangesXml);
                Assert.Contains(fields, f => f.FieldName == SysFields.Id && f.NewValue == sysId);
                Assert.Contains(fields, f => f.FieldName == SysFields.Name && f.NewValue == "Audited app");

                // Readers of the audit rows are not the readers of `st_api_key`, so neither the secret segment nor its hash belongs here.
                Assert.True(ApiKeyFormat.TryParse(result.ApiKey, out _, out string secret));
                Assert.DoesNotContain(secret, entry.ChangesXml, StringComparison.Ordinal);
                Assert.DoesNotContain("hashed_key", entry.ChangesXml, StringComparison.Ordinal);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Disabling data change auditing does not silence deployment-level operations")]
        public void CreateApiKey_ChangeAuditDisabled_StillWrites()
        {
            string sysId = "audit-" + Guid.NewGuid().ToString("N");
            try
            {
                // `ChangeEnabled` exists for business data history that grows too large. Turning it off must not silence deployment changes.
                var bo = CreateBo(out var writer, enabled: true, changeEnabled: false);

                bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "Change audit off" });

                Assert.Single(writer.Entries);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Deployment-level operations leave no trail when global auditing is disabled")]
        public void CreateApiKey_AuditDisabled_WritesNothing()
        {
            string sysId = "audit-" + Guid.NewGuid().ToString("N");
            try
            {
                var bo = CreateBo(out var writer, enabled: false);

                bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "Audit off" });

                Assert.Empty(writer.Entries);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey succeeds when the application name contains a control character XML forbids, and the audit reads back the original value")]
        public void CreateApiKey_NameWithControlCharacter_WritesReadableAudit()
        {
            string sysId = "audit-" + Guid.NewGuid().ToString("N");
            const string name = "Pasted\u0001app";
            try
            {
                var bo = CreateBo(out var writer);

                var result = bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = name });

                Assert.False(string.IsNullOrEmpty(result.ApiKey));
                var fields = ChangeDiffGramReader.Read(SingleChange(writer).ChangesXml);
                Assert.Contains(fields, f => f.FieldName == SysFields.Name && f.NewValue == name);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey still returns the key when the audit write fails (the key is already stored, and without the secret it is useless) and logs an error")]
        public void CreateApiKey_AuditWriteFails_StillReturnsKeyAndLogsError()
        {
            string sysId = "audit-" + Guid.NewGuid().ToString("N");
            var loggers = new RecordingLoggerFactory();
            try
            {
                var bo = CreateBo(new ThrowingAuditLogWriter(), loggers);

                var result = bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "Audit sink down" });

                Assert.True(ApiKeyFormat.TryParse(result.ApiKey, out string parsedId, out _));
                Assert.Equal(sysId, parsedId);
                var error = Assert.Single(loggers.Entries, e => e.Level == LogLevel.Error);
                Assert.IsType<InvalidOperationException>(error.Exception);
                Assert.Contains(sysId, error.Message, StringComparison.Ordinal);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        private void DeleteKey(string sysId)
        {
            var dbType = ConnectionManager.GetConnectionInfo(DbCategoryIds.Common).DatabaseType;
            string sql = $"DELETE FROM {dbType.QuoteIdentifier("st_api_key")} " +
                         $"WHERE {dbType.QuoteIdentifier("sys_id")} = {{0}}";
            new DbAccess(DbCategoryIds.Common, ConnectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, sysId));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator account commands leave an audit entry each, and none holds the password or its hash")]
        public void OperatorCommands_WriteAuditWithoutPassword()
        {
            string operatorId = "op" + Guid.NewGuid().ToString("N")[..16];
            const string password = "operator pass phrase";
            try
            {
                var bo = CreateBo(out var writer);

                bo.AddOperator(new AddOperatorArgs { OperatorId = operatorId, OperatorName = "Ops", Password = password });
                bo.DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });
                bo.ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = password });

                var entries = writer.Entries.Select(e => Assert.IsType<ChangeAuditEntry>(e)).ToList();
                Assert.Equal(["System.AddOperator", "System.DisableOperator", "System.ResetOperatorPassword"], entries.Select(e => e.Source));
                Assert.All(entries, entry =>
                {
                    Assert.Equal("st_operator", entry.ChangeTableName);
                    Assert.Equal(operatorId, entry.RowKey);
                    Assert.DoesNotContain(password, entry.ChangesXml, StringComparison.Ordinal);
                    Assert.DoesNotContain("v2.", entry.ChangesXml, StringComparison.Ordinal);
                });
                Assert.Contains(ChangeDiffGramReader.Read(entries[0].ChangesXml), f => f.FieldName == SysFields.Id && f.NewValue == operatorId);
            }
            finally
            {
                new DbAccess(DbCategoryIds.Common, ConnectionManager).Execute(
                    new DbCommandSpec(DbCommandKind.NonQuery, "DELETE FROM st_operator WHERE sys_id = {0}", operatorId));
            }
        }

        private sealed class CapturingAuditLogWriter : IAuditLogWriter
        {
            public List<AuditEntry> Entries { get; } = [];

            public void Write(AuditEntry entry) => Entries.Add(entry);
        }

        private sealed class ThrowingAuditLogWriter : IAuditLogWriter
        {
            public void Write(AuditEntry entry) => throw new InvalidOperationException("Audit sink unavailable.");
        }
    }
}
