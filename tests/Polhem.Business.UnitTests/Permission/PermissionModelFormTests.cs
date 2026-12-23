using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.UnitTests.Fakes;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Filters;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;
using Polhem.Repository.Form;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    /// <summary>
    /// The company permission model form (<c>PermissionModel</c>): what a save checks, what it writes beyond the
    /// payload, and that it clears the company's permission snapshot.
    /// </summary>
    public class PermissionModelFormTests : IClassFixture<PermittedSharedDbFixture>
    {
        private const string CompanyId = "PERMMODEL";
        private const string RuleTable = "PermissionModelRule";
        private const string MemberTable = "PermissionModelMember";

        private readonly PermittedSharedDbFixture _fx;
        private readonly DataFormRepository _repository;

        public PermissionModelFormTests(PermittedSharedDbFixture fx)
        {
            _fx = fx;
            string databaseId = TestDbConventions.GetDatabaseId(DatabaseType.SQLite, "company");
            var defineAccess = fx.GetRequiredService<IDefineAccess>();
            _repository = new DataFormRepository(
                TestRepositoryContext.Create(
                    fx.GetRequiredService<IDbConnectionManager>(),
                    defineAccess: defineAccess,
                    dbAccessFactory: fx.GetRequiredService<IDbAccessFactory>()),
                SysProgIds.PermissionModel,
                defineAccess.GetFormSchema(SysProgIds.PermissionModel),
                databaseId,
                CompanyId);
        }

        /// <summary>Answers with the snapshot the test specifies and records which companies were evicted.</summary>
        private sealed class RecordingRolePermissionService : IRolePermissionService
        {
            private readonly CompanyRolePermissions? _snapshot;
            public RecordingRolePermissionService(params PermissionModelMemberRow[] members)
                => _snapshot = new CompanyRolePermissions(CompanyId, [], [], [], [], members);
            private RecordingRolePermissionService(CompanyRolePermissions? snapshot) => _snapshot = snapshot;
            /// <summary>A service that has no snapshot for the company, as before its first load.</summary>
            public static RecordingRolePermissionService WithoutSnapshot() => new((CompanyRolePermissions?)null);
            public List<string> Removed { get; } = [];
            public CompanyRolePermissions? Get(string companyId) => _snapshot;
            public void Remove(string companyId) => Removed.Add(companyId);
        }

        private class RecordingRolePermissionRepository : IRolePermissionRepository
        {
            public List<string> Notified { get; } = [];
            public IReadOnlyList<RoleGrantRow> GetRoleGrants(string databaseId, string companyId) => [];
            public IReadOnlyList<UserRoleRow> GetUserRoles(string databaseId, string companyId) => [];
            public virtual void NotifyPermissionsChanged(string companyId) => Notified.Add(companyId);
        }

        /// <summary>Stands for a deployment whose cache-notify database cannot be reached.</summary>
        private sealed class FailingRolePermissionRepository : RecordingRolePermissionRepository
        {
            public override void NotifyPermissionsChanged(string companyId)
                => throw new InvalidOperationException("No cache-notify database.");
        }

        /// <summary>The form belongs to the fail-closed PermissionModel model, and the test session holds no role.</summary>
        private sealed class AllowAllAuthorization : ICompanyAuthorizationService
        {
            public bool Can(SessionCompanyScope companyScope, string modelId, PermissionActions action) => true;
            public bool Can(Guid accessToken, string modelId, PermissionActions action) => true;
        }

        private sealed class UnrestrictedScopeResolver : IScopeResolver
        {
            public FilterNode? ResolveFilter(SessionCompanyScope companyScope, string modelId, PermissionActions action, FormSchema formSchema) => null;
            public FilterNode? ResolveFilter(Guid accessToken, string modelId, PermissionActions action, FormSchema formSchema) => null;
        }

        private sealed class StubFactory : IRepositoryFactory
        {
            private readonly IDataFormRepository _repository;
            private readonly IRolePermissionRepository _permissions;
            public StubFactory(IDataFormRepository repository, IRolePermissionRepository permissions)
            {
                _repository = repository;
                _permissions = permissions;
            }
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository
                => (T)_repository;
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => (T)_repository;
            public T Create<T>(Guid accessToken = default) where T : class
                => _permissions as T ?? throw new NotSupportedException();
        }

        private PermissionModelBusinessObject CreateBo(
            RecordingRolePermissionService? service = null, RecordingRolePermissionRepository? repository = null)
        {
            var accessToken = Guid.NewGuid();
            _fx.GetRequiredService<ISessionInfoService>().Set(new SessionInfo
            {
                AccessToken = accessToken,
                UserId = "perm_model_test",
                UserName = "perm_model_test",
                CompanyId = CompanyId,
                ExpiredAt = DateTime.UtcNow.AddHours(1),
                ApiEncryptionKey = [],
            });
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IRepositoryFactory), new StubFactory(_repository, repository ?? new RecordingRolePermissionRepository())),
                (typeof(IRolePermissionService), service ?? new RecordingRolePermissionService()),
                (typeof(ICompanyAuthorizationService), new AllowAllAuthorization()),
                (typeof(IScopeResolver), new UnrestrictedScopeResolver()),
                (typeof(ICompanyInfoService), new StubCompanyInfoService(new CompanyInfo { CompanyId = CompanyId })));
            return new PermissionModelBusinessObject(ctx, accessToken, SysProgIds.PermissionModel);
        }

        private DataSet NewModel(Guid rowId, string modelId, PermissionActions[] actions, params string[] members)
        {
            var dataSet = _repository.GetNewData();
            var master = dataSet.Tables[SysProgIds.PermissionModel]!.Rows[0];
            master[SysFields.RowId] = rowId;
            master["model_id"] = modelId;
            master["display_name"] = modelId;
            foreach (var action in actions) AddRule(dataSet, rowId, action);
            foreach (var progId in members) AddMember(dataSet, rowId, progId);
            return dataSet;
        }

        private static void AddRule(DataSet dataSet, Guid masterRowId, PermissionActions action)
        {
            var table = dataSet.Tables[RuleTable]!;
            var row = table.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = masterRowId;
            row["action"] = (int)action;
            row["scope"] = (int)ScopeStrategy.Inherit;
            table.Rows.Add(row);
        }

        private static void AddMember(DataSet dataSet, Guid masterRowId, string progId)
        {
            var table = dataSet.Tables[MemberTable]!;
            var row = table.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = masterRowId;
            row["prog_id"] = progId;
            table.Rows.Add(row);
        }

        private static readonly PermissionActions[] s_crud =
            [PermissionActions.Create, PermissionActions.Read, PermissionActions.Update, PermissionActions.Delete];

        private static string RunId() => Guid.NewGuid().ToString("N")[..8];

        private UserMessageException SaveFails(DataSet dataSet)
            => Assert.Throws<UserMessageException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving a model stamps its id on every rule and member, writes each ProgId as registered, and clears the company's permission snapshot")]
        public void Save_NewModel_StampsModelIdAndInvalidatesSnapshot()
        {
            var service = new RecordingRolePermissionService();
            var notifier = new RecordingRolePermissionRepository();
            var rowId = Guid.NewGuid();
            string modelId = $"M{RunId()}";
            try
            {
                CreateBo(service, notifier).Save(new SaveArgs { DataSet = NewModel(rowId, modelId, s_crud, "category") });

                var stored = _repository.GetData(rowId)!;
                Assert.All(stored.Tables[RuleTable]!.Rows.Cast<DataRow>(), row => Assert.Equal(modelId, row["model_id"]));
                var member = Assert.Single(stored.Tables[MemberTable]!.Rows.Cast<DataRow>());
                Assert.Equal(modelId, member["model_id"]);
                Assert.Equal("Category", member["prog_id"]);
                Assert.Equal([CompanyId], service.Removed);
                Assert.Equal([CompanyId], notifier.Notified);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a member that is not a registered function")]
        public void Save_UnregisteredMember_IsRefused()
        {
            var ex = SaveFails(NewModel(Guid.NewGuid(), $"M{RunId()}", s_crud, "NoSuchForm"));

            Assert.Equal(PolhemMessages.PermissionModelMemberNotRegistered, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a member whose offered actions the rules do not grant")]
        public void Save_UncoveredActions_AreRefused()
        {
            var ex = SaveFails(NewModel(Guid.NewGuid(), $"M{RunId()}", [PermissionActions.Read], "Customer"));

            Assert.Equal(PolhemMessages.PermissionModelActionsUncovered, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses an action listed twice")]
        public void Save_DuplicatedAction_IsRefused()
        {
            var ex = SaveFails(NewModel(Guid.NewGuid(), $"M{RunId()}", [.. s_crud, PermissionActions.Read], "Customer"));

            Assert.Equal(PolhemMessages.PermissionModelRuleDuplicated, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a member that another of the company's models lists, whatever its casing")]
        public void Save_MemberOfAnotherModel_IsRefused()
        {
            var service = new RecordingRolePermissionService(new PermissionModelMemberRow("Other", "Supplier"));

            var ex = Assert.Throws<UserMessageException>(() => CreateBo(service).Save(
                new SaveArgs { DataSet = NewModel(Guid.NewGuid(), $"M{RunId()}", s_crud, "SUPPLIER") }));

            Assert.Equal(PolhemMessages.PermissionModelMemberInOtherModel, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a change to the id of a saved model")]
        public void Save_ChangedModelId_IsRefused()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewModel(rowId, $"M{RunId()}", s_crud, "Shipper") });
                var dataSet = _repository.GetData(rowId)!;
                dataSet.Tables[SysProgIds.PermissionModel]!.Rows[0]["model_id"] = $"R{RunId()}";

                var ex = SaveFails(dataSet);

                Assert.Equal(PolhemMessages.PermissionModelIdChanged, ex.MessageKey);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A payload that carries only the rows it changes is checked against the stored rules and members as well")]
        public void Save_PartialPayload_IsCheckedAgainstTheStoredRecord()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewModel(rowId, $"M{RunId()}", s_crud, "Product") });

                // Deleting the Read rule alone: the payload no longer carries the member that offers Read.
                var stored = _repository.GetData(rowId)!;
                var readRule = stored.Tables[RuleTable]!.Rows.Cast<DataRow>()
                    .Single(row => (int)PermissionActions.Read == ValueUtilities.CInt(row["action"]));
                readRule.Delete();
                var partial = stored.GetChanges()!;
                if (!partial.Tables[SysProgIds.PermissionModel]!.Rows.Cast<DataRow>().Any())
                {
                    partial.Tables[SysProgIds.PermissionModel]!.ImportRow(stored.Tables[SysProgIds.PermissionModel]!.Rows[0]);
                }
                Assert.Empty(partial.Tables[MemberTable]!.Rows.Cast<DataRow>());

                var ex = SaveFails(partial);

                Assert.Equal(PolhemMessages.PermissionModelActionsUncovered, ex.MessageKey);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Entering a ProgId that is not registered reports an error on the field, and a registered one does not")]
        public void FieldValueChange_ReportsUnregisteredProgId()
        {
            var bo = CreateBo();

            var unknown = bo.FieldValueChange(new FieldValueChangeArgs { TableName = MemberTable, FieldName = "prog_id", Value = "NoSuchForm" });
            var known = bo.FieldValueChange(new FieldValueChangeArgs { TableName = MemberTable, FieldName = "prog_id", Value = "order" });

            Assert.True(unknown.Errors.ContainsKey("prog_id"));
            Assert.Empty(known.Errors);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving rules or members without their model is refused by the write scope, before the form checks run")]
        public void Save_DetailsWithoutMaster_AreRefused()
        {
            var dataSet = NewModel(Guid.NewGuid(), $"M{RunId()}", s_crud, "Customer");
            var masterTable = dataSet.Tables[SysProgIds.PermissionModel]!;
            masterTable.Rows.Remove(masterTable.Rows[0]);

            var ex = Assert.Throws<ForbiddenException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));

            Assert.Equal(PolhemMessages.PermissionDetailOutOfScope, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving two models at once is refused")]
        public void Save_TwoMasters_AreRefused()
        {
            var dataSet = NewModel(Guid.NewGuid(), $"M{RunId()}", s_crud, "Customer");
            var masterTable = dataSet.Tables[SysProgIds.PermissionModel]!;
            var second = masterTable.NewRow();
            second[SysFields.RowId] = Guid.NewGuid();
            second["model_id"] = $"M{RunId()}";
            masterTable.Rows.Add(second);

            var ex = SaveFails(dataSet);

            Assert.Equal(PolhemMessages.SaveOneRecordRequired, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a rule that combines several actions")]
        public void Save_CombinedAction_IsRefused()
        {
            var ex = SaveFails(NewModel(Guid.NewGuid(), $"M{RunId()}",
                [PermissionActions.Create | PermissionActions.Read], "Customer"));

            Assert.Equal(PolhemMessages.PermissionModelRuleInvalidAction, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a member listed twice, whatever its casing")]
        public void Save_DuplicatedMember_IsRefused()
        {
            var ex = SaveFails(NewModel(Guid.NewGuid(), $"M{RunId()}", s_crud, "Customer", "CUSTOMER"));

            Assert.Equal(PolhemMessages.PermissionModelMemberDuplicated, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Deleting a model clears the company's permission snapshot and announces the change")]
        public void Delete_Model_InvalidatesSnapshot()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewModel(rowId, $"M{RunId()}", s_crud, "Employee") });
                var service = new RecordingRolePermissionService();
                var notifier = new RecordingRolePermissionRepository();

                CreateBo(service, notifier).Delete(new DeleteArgs { RowId = rowId });

                Assert.Null(_repository.GetData(rowId));
                Assert.Equal([CompanyId], service.Removed);
                Assert.Equal([CompanyId], notifier.Notified);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A save still succeeds and clears the local snapshot when the change cannot be announced")]
        public void Save_AnnouncementFails_SaveSucceeds()
        {
            var service = new RecordingRolePermissionService();
            var rowId = Guid.NewGuid();
            try
            {
                var ex = Record.Exception(() => CreateBo(service, new FailingRolePermissionRepository())
                    .Save(new SaveArgs { DataSet = NewModel(rowId, $"M{RunId()}", s_crud, "Department") }));

                Assert.Null(ex);
                Assert.NotNull(_repository.GetData(rowId));
                Assert.Equal([CompanyId], service.Removed);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving a stored model again keeps its rules and members and clears the snapshot")]
        public void Save_StoredModelAgain_KeepsItsRows()
        {
            var service = new RecordingRolePermissionService();
            var rowId = Guid.NewGuid();
            string modelId = $"M{RunId()}";
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewModel(rowId, modelId, s_crud, "Supplier") });
                var stored = _repository.GetData(rowId)!;
                stored.Tables[SysProgIds.PermissionModel]!.Rows[0]["display_name"] = "Renamed";

                CreateBo(service).Save(new SaveArgs { DataSet = stored });

                var reread = _repository.GetData(rowId)!;
                Assert.Equal("Renamed", reread.Tables[SysProgIds.PermissionModel]!.Rows[0]["display_name"]);
                Assert.Equal(s_crud.Length, reread.Tables[RuleTable]!.Rows.Count);
                Assert.Equal(modelId, Assert.Single(reread.Tables[MemberTable]!.Rows.Cast<DataRow>())["model_id"]);
                Assert.Equal([CompanyId], service.Removed);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A model saves when the company has no permission snapshot yet")]
        public void Save_NoSnapshot_Saves()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo(RecordingRolePermissionService.WithoutSnapshot())
                    .Save(new SaveArgs { DataSet = NewModel(rowId, $"M{RunId()}", s_crud, "Category") });

                Assert.NotNull(_repository.GetData(rowId));
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A payload without any model row saves nothing and does not throw")]
        public void Save_EmptyPayload_SavesNothing()
        {
            var dataSet = _repository.GetNewData();
            dataSet.Tables[SysProgIds.PermissionModel]!.Rows.Clear();

            var ex = Record.Exception(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));

            Assert.Null(ex);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a rule that comes without its model")]
        public void Save_RuleWithoutItsModel_IsRefused()
        {
            var dataSet = NewModel(Guid.NewGuid(), $"M{RunId()}", s_crud);
            dataSet.Tables[SysProgIds.PermissionModel]!.Rows.Clear();
            foreach (DataRow rule in dataSet.Tables[RuleTable]!.Rows) { rule[SysFields.MasterRowId] = Guid.Empty; }

            Assert.Throws<ForbiddenException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a stored model under the id of another one, even as its original value")]
        public void Save_ModelIdOfAnotherModel_IsRefused()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewModel(rowId, $"M{RunId()}", s_crud) });
                var dataSet = _repository.GetData(rowId)!;
                var model = dataSet.Tables[SysProgIds.PermissionModel]!.Rows[0];
                model["model_id"] = "OTHER";
                model.AcceptChanges();

                Assert.Equal(PolhemMessages.PermissionModelIdChanged, SaveFails(dataSet).MessageKey);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(RuleTable)]
        [InlineData(MemberTable)]
        [DisplayName("Saving refuses a row of another model that the payload lists as unchanged")]
        public void Save_UnchangedRowOfAnotherModel_IsRefused(string table)
        {
            var (own, other) = (Guid.NewGuid(), Guid.NewGuid());
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewModel(own, $"M{RunId()}", s_crud) });
                CreateBo().Save(new SaveArgs { DataSet = NewModel(other, $"M{RunId()}", s_crud, "Category") });
                var dataSet = _repository.GetData(own)!;
                // Replaces the row's own counterpart, so the model has no duplicated action.
                if (table == RuleTable) { dataSet.Tables[table]!.Rows.Clear(); }
                foreach (DataRow foreign in _repository.GetData(other)!.Tables[table]!.Rows) { dataSet.Tables[table]!.ImportRow(foreign); }

                var ex = Record.Exception(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));

                Assert.True(ex is ForbiddenException or UserMessageException, ex?.ToString());
                Assert.NotEmpty(_repository.GetData(other)!.Tables[table]!.Rows);
            }
            finally
            {
                TryDelete(own);
                TryDelete(other);
            }
        }

        private void TryDelete(Guid rowId)
        {
            try { _repository.Delete(rowId); } catch (InvalidOperationException) { /* best effort */ }
        }
    }
}
