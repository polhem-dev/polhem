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
    /// The company role form (<c>Role</c>): what a save checks, what it writes beyond the payload, and that it clears
    /// the company's permission snapshot.
    /// </summary>
    public class RoleFormTests : IClassFixture<PermittedSharedDbFixture>
    {
        private const string CompanyId = "ROLEFORM";
        private const string GrantTable = "RoleGrant";
        private const string UserTable = "RoleUser";
        private const string GrantableModel = "PermGateModel";
        private const string KnownUser = "role_user";
        private const string ForeignUser = "other_company_user";
        private const string CompanyDatabaseId = "company_roleform";
        private static readonly Guid s_knownUserRowId = Guid.NewGuid();
        private static readonly Guid s_foreignUserRowId = Guid.NewGuid();
        private static readonly Guid s_sameIdElsewhereRowId = Guid.NewGuid();

        private readonly PermittedSharedDbFixture _fx;
        private readonly DataFormRepository _repository;

        public RoleFormTests(PermittedSharedDbFixture fx)
        {
            _fx = fx;
            string databaseId = TestDbConventions.GetDatabaseId(DatabaseType.SQLite, "company");
            var defineAccess = fx.GetRequiredService<IDefineAccess>();
            _repository = new DataFormRepository(
                TestRepositoryContext.Create(
                    fx.GetRequiredService<IDbConnectionManager>(),
                    defineAccess: defineAccess,
                    dbAccessFactory: fx.GetRequiredService<IDbAccessFactory>()),
                SysProgIds.Role,
                defineAccess.GetFormSchema(SysProgIds.Role),
                databaseId,
                CompanyId);
        }

        private sealed class RecordingRolePermissionService : IRolePermissionService
        {
            public List<string> Removed { get; } = [];
            public CompanyRolePermissions? Get(string companyId) => null;
            public void Remove(string companyId) => Removed.Add(companyId);
        }

        private sealed class RecordingRolePermissionRepository : IRolePermissionRepository
        {
            public List<string> Notified { get; } = [];
            public IReadOnlyList<RoleGrantRow> GetRoleGrants(string databaseId, string companyId) => [];
            public IReadOnlyList<UserRoleRow> GetUserRoles(string databaseId, string companyId) => [];
            public void NotifyPermissionsChanged(string companyId) => Notified.Add(companyId);
        }

        /// <summary>Answers with the models of the test definition files.</summary>
        private sealed class DefinitionPermissionModelService : IPermissionModelService
        {
            private readonly ComposedPermissionModels _models;
            public DefinitionPermissionModelService(IDefineAccess defineAccess)
                => _models = ComposedPermissionModels.Compose(
                    defineAccess.GetProgramSettings(), defineAccess.GetPermissionModels(), null);
            public ComposedPermissionModels? Get(string companyId) => _models;
        }

        /// <summary>
        /// Knows <see cref="KnownUser"/>, an account of the test company in <see cref="CompanyDatabaseId"/>, whose
        /// login id it matches whatever the casing, and names the accounts of another company in the same database.
        /// </summary>
        private sealed class OneUserCompanyRepository : ICompanyUserRepository
        {
            private static readonly CompanyUserRow s_known = new(s_knownUserRowId, CompanyId, KnownUser, KnownUser, true);
            public CompanyUserRow? FindAccount(string databaseId, string companyId, string userId)
                => databaseId == CompanyDatabaseId && companyId == CompanyId
                    && string.Equals(userId, KnownUser, StringComparison.OrdinalIgnoreCase) ? s_known : null;
            public CompanyUserRow? FindAccount(string databaseId, string companyId, Guid userRowId)
                => databaseId == CompanyDatabaseId && companyId == CompanyId && userRowId == s_knownUserRowId ? s_known : null;
            public string GetUserId(string databaseId, Guid userRowId)
                => databaseId != CompanyDatabaseId ? string.Empty
                    : userRowId == s_knownUserRowId || userRowId == s_sameIdElsewhereRowId ? KnownUser
                    : userRowId == s_foreignUserRowId ? ForeignUser
                    : string.Empty;
            public IReadOnlyList<CompanyUserRow> ListAccessible(string databaseId, string companyId) => throw new NotSupportedException();
            public IReadOnlyList<CompanyUserRow> ListOwned(string databaseId, string companyId) => throw new NotSupportedException();
            public bool VerifyPassword(string databaseId, Guid userRowId, string password, out string sessionStamp) => throw new NotSupportedException();
            public bool ResetPassword(string databaseId, string ownerCompanyId, Guid userRowId, string passwordHash) => throw new NotSupportedException();
            public bool ChangePassword(string databaseId, string ownerCompanyId, Guid userRowId, string verifiedStamp, string passwordHash) => throw new NotSupportedException();
            public UserLocale GetLocale(string databaseId, Guid userRowId) => throw new NotSupportedException();
        }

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
            private readonly object[] _repositories;
            public StubFactory(IDataFormRepository repository, params object[] repositories)
            {
                _repository = repository;
                _repositories = repositories;
            }
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository
                => (T)_repository;
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => (T)_repository;
            public T Create<T>(Guid accessToken = default) where T : class
                => _repositories.OfType<T>().FirstOrDefault() ?? throw new NotSupportedException();
        }

        private RoleBusinessObject CreateBo(
            RecordingRolePermissionService? service = null, RecordingRolePermissionRepository? notifier = null)
        {
            var accessToken = Guid.NewGuid();
            _fx.GetRequiredService<ISessionInfoService>().Set(new SessionInfo
            {
                AccessToken = accessToken,
                UserId = "role_form_test",
                UserName = "role_form_test",
                CompanyId = CompanyId,
                ExpiredAt = DateTime.UtcNow.AddHours(1),
                ApiEncryptionKey = [],
            });
            var factory = new StubFactory(_repository,
                notifier ?? new RecordingRolePermissionRepository(), new OneUserCompanyRepository());
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IRepositoryFactory), factory),
                (typeof(IRolePermissionService), service ?? new RecordingRolePermissionService()),
                (typeof(IPermissionModelService), new DefinitionPermissionModelService(_fx.GetRequiredService<IDefineAccess>())),
                (typeof(ICompanyAuthorizationService), new AllowAllAuthorization()),
                (typeof(IScopeResolver), new UnrestrictedScopeResolver()),
                (typeof(ICompanyInfoService), new StubCompanyInfoService(new CompanyInfo { CompanyId = CompanyId, CompanyDatabaseId = CompanyDatabaseId })));
            return new RoleBusinessObject(ctx, accessToken, SysProgIds.Role);
        }

        private DataSet NewRole(Guid rowId, string roleId, (string Model, PermissionActions Action)[] grants, params string[] users)
        {
            // Through the business object, which adds the login id column the framework leaves out of a virtual field.
            var dataSet = CreateBo().GetNewData(new GetNewDataArgs()).DataSet!;
            var master = dataSet.Tables[SysProgIds.Role]!.Rows[0];
            master[SysFields.RowId] = rowId;
            master[SysFields.Id] = roleId;
            master[SysFields.Name] = roleId;
            foreach (var (model, action) in grants) AddGrant(dataSet, rowId, model, action);
            foreach (var userId in users) AddUser(dataSet, rowId, userId);
            return dataSet;
        }

        private static void AddGrant(DataSet dataSet, Guid masterRowId, string modelId, PermissionActions action,
            ScopeStrategy scope = ScopeStrategy.All)
        {
            var table = dataSet.Tables[GrantTable]!;
            var row = table.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = masterRowId;
            row["model_id"] = modelId;
            row["action"] = (int)action;
            row["scope"] = (int)scope;
            table.Rows.Add(row);
        }

        private static void AddUser(DataSet dataSet, Guid masterRowId, string userId)
        {
            var table = dataSet.Tables[UserTable]!;
            var row = table.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = masterRowId;
            row["user_id"] = userId;
            table.Rows.Add(row);
        }

        private static readonly (string, PermissionActions)[] s_readGrant = [(GrantableModel, PermissionActions.Read)];

        private static string RunId() => Guid.NewGuid().ToString("N")[..8];

        private UserMessageException SaveFails(DataSet dataSet)
            => Assert.Throws<UserMessageException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Save returns the users with their login ids, so the record can be edited again without a reload")]
        public void Save_ReturnedRecord_CarriesLoginIds()
        {
            var rowId = Guid.NewGuid();
            try
            {
                var result = CreateBo().Save(new SaveArgs
                {
                    DataSet = NewRole(rowId, $"R{RunId()}", [(GrantableModel, PermissionActions.Read)], KnownUser),
                });

                var user = Assert.Single(result.DataSet!.Tables[UserTable]!.Rows.Cast<DataRow>());
                Assert.Equal(KnownUser, user["user_id"]);
                Assert.Equal(DataRowState.Unchanged, user.RowState);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving a role stamps its id on every grant and user, writes each model id as declared, and clears the company's permission snapshot")]
        public void Save_NewRole_StampsRoleIdAndInvalidatesSnapshot()
        {
            var service = new RecordingRolePermissionService();
            var notifier = new RecordingRolePermissionRepository();
            var rowId = Guid.NewGuid();
            string roleId = $"R{RunId()}";
            try
            {
                CreateBo(service, notifier).Save(new SaveArgs
                {
                    DataSet = NewRole(rowId, roleId, [("permgatemodel", PermissionActions.Read), (GrantableModel, PermissionActions.Update)], $" {KnownUser} "),
                });

                var stored = _repository.GetData(rowId)!;
                Assert.All(stored.Tables[GrantTable]!.Rows.Cast<DataRow>(), row =>
                {
                    Assert.Equal(roleId, row["role_id"]);
                    Assert.Equal(GrantableModel, row["model_id"]);
                });
                var user = Assert.Single(stored.Tables[UserTable]!.Rows.Cast<DataRow>());
                Assert.Equal(roleId, user["role_id"]);
                Assert.Equal(s_knownUserRowId, ValueUtilities.CGuid(user["user_rowid"]));
                Assert.Equal([CompanyId], service.Removed);
                Assert.Equal([CompanyId], notifier.Notified);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a grant of a permission model the company does not have")]
        public void Save_UnknownModel_IsRefused()
        {
            var ex = SaveFails(NewRole(Guid.NewGuid(), $"R{RunId()}", [("NoSuchModel", PermissionActions.Read)]));

            Assert.Equal(PolhemMessages.RoleGrantModelUnknown, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a grant of an action its permission model cannot grant")]
        public void Save_ActionTheModelCannotGrant_IsRefused()
        {
            var ex = SaveFails(NewRole(Guid.NewGuid(), $"R{RunId()}", [(GrantableModel, PermissionActions.Print)]));

            Assert.Equal(PolhemMessages.RoleGrantActionNotGranted, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a grant that combines several actions")]
        public void Save_CombinedAction_IsRefused()
        {
            var ex = SaveFails(NewRole(Guid.NewGuid(), $"R{RunId()}",
                [(GrantableModel, PermissionActions.Create | PermissionActions.Read)]));

            Assert.Equal(PolhemMessages.RoleGrantInvalidAction, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a grant whose record scope is not defined")]
        public void Save_UndefinedScope_IsRefused()
        {
            var rowId = Guid.NewGuid();
            var dataSet = NewRole(rowId, $"R{RunId()}", []);
            AddGrant(dataSet, rowId, GrantableModel, PermissionActions.Read, (ScopeStrategy)99);

            var ex = SaveFails(dataSet);

            Assert.Equal(PolhemMessages.RoleGrantInvalidAction, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses the same action of a model granted twice, whatever the model id's casing")]
        public void Save_DuplicatedGrant_IsRefused()
        {
            var ex = SaveFails(NewRole(Guid.NewGuid(), $"R{RunId()}",
                [(GrantableModel, PermissionActions.Read), ("PERMGATEMODEL", PermissionActions.Read)]));

            Assert.Equal(PolhemMessages.RoleGrantDuplicated, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a user who cannot sign in to the company")]
        public void Save_UnknownUser_IsRefused()
        {
            var ex = SaveFails(NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant, "nobody"));

            Assert.Equal(PolhemMessages.RoleUserUnknown, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a user listed twice, whatever the casing")]
        public void Save_DuplicatedUser_IsRefused()
        {
            var ex = SaveFails(NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant, KnownUser, KnownUser.ToUpperInvariant()));

            Assert.Equal(PolhemMessages.RoleUserDuplicated, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a change to the id of a saved role")]
        public void Save_ChangedRoleId_IsRefused()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(rowId, $"R{RunId()}", s_readGrant) });
                var dataSet = _repository.GetData(rowId)!;
                dataSet.Tables[SysProgIds.Role]!.Rows[0][SysFields.Id] = $"X{RunId()}";

                var ex = SaveFails(dataSet);

                Assert.Equal(PolhemMessages.RoleIdChanged, ex.MessageKey);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A payload that carries only the rows it changes is checked against the stored grants as well")]
        public void Save_PartialPayload_IsCheckedAgainstTheStoredRecord()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(rowId, $"R{RunId()}", s_readGrant) });

                // Adding a second Read grant alone: only the stored row shows it duplicates one.
                var stored = _repository.GetData(rowId)!;
                stored.AcceptChanges();
                AddGrant(stored, rowId, GrantableModel, PermissionActions.Read);
                var partial = stored.GetChanges()!;
                partial.Tables[SysProgIds.Role]!.ImportRow(stored.Tables[SysProgIds.Role]!.Rows[0]);
                Assert.Single(partial.Tables[GrantTable]!.Rows.Cast<DataRow>());

                var ex = SaveFails(partial);

                Assert.Equal(PolhemMessages.RoleGrantDuplicated, ex.MessageKey);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving two roles at once is refused")]
        public void Save_TwoMasters_AreRefused()
        {
            var dataSet = NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant);
            var masterTable = dataSet.Tables[SysProgIds.Role]!;
            var second = masterTable.NewRow();
            second[SysFields.RowId] = Guid.NewGuid();
            second[SysFields.Id] = $"R{RunId()}";
            masterTable.Rows.Add(second);

            var ex = SaveFails(dataSet);

            Assert.Equal(PolhemMessages.SaveOneRecordRequired, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Entering an unknown permission model or user reports an error on the field, and known ones do not")]
        public void FieldValueChange_ReportsUnknownModelAndUser()
        {
            var bo = CreateBo();

            var unknownModel = bo.FieldValueChange(new FieldValueChangeArgs { TableName = GrantTable, FieldName = "model_id", Value = "NoSuchModel" });
            var knownModel = bo.FieldValueChange(new FieldValueChangeArgs { TableName = GrantTable, FieldName = "model_id", Value = GrantableModel });
            var unknownUser = bo.FieldValueChange(new FieldValueChangeArgs { TableName = UserTable, FieldName = "user_id", Value = "nobody" });
            var knownUser = bo.FieldValueChange(new FieldValueChangeArgs { TableName = UserTable, FieldName = "user_id", Value = KnownUser });
            var empty = bo.FieldValueChange(new FieldValueChangeArgs { TableName = UserTable, FieldName = "user_id", Value = "" });

            Assert.True(unknownModel.Errors.ContainsKey("model_id"));
            Assert.Empty(knownModel.Errors);
            Assert.True(unknownUser.Errors.ContainsKey("user_id"));
            Assert.Null(unknownUser.Values);
            Assert.Empty(knownUser.Errors);
            Assert.Equal(s_knownUserRowId, knownUser.Values!.Rows[0]["user_rowid"]);
            Assert.Empty(empty.Errors);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Reading a role fills each user's login id from the stored user row id and leaves the record unchanged")]
        public void GetData_FillsLoginIdsFromRowIds()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(rowId, $"R{RunId()}", s_readGrant, KnownUser) });

                var dataSet = CreateBo().GetData(new GetDataArgs { RowId = rowId }).DataSet!;

                var user = Assert.Single(dataSet.Tables[UserTable]!.Rows.Cast<DataRow>());
                Assert.Equal(KnownUser, user["user_id"]);
                Assert.Equal(s_knownUserRowId, ValueUtilities.CGuid(user["user_rowid"]));
                Assert.Null(dataSet.Tables[UserTable]!.GetChanges());
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A user row that carries only its row id is checked by the login id it names, and an unknown row id is refused")]
        public void Save_RowIdOnlyUser_IsCheckedByItsLoginId()
        {
            var rowId = Guid.NewGuid();
            try
            {
                var known = NewRole(rowId, $"R{RunId()}", s_readGrant, string.Empty);
                known.Tables[UserTable]!.Rows[0]["user_rowid"] = s_knownUserRowId;
                CreateBo().Save(new SaveArgs { DataSet = known });
                var stored = Assert.Single(_repository.GetData(rowId)!.Tables[UserTable]!.Rows.Cast<DataRow>());
                Assert.Equal(s_knownUserRowId, ValueUtilities.CGuid(stored["user_rowid"]));

                var unknown = NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant, string.Empty);
                unknown.Tables[UserTable]!.Rows[0]["user_rowid"] = Guid.NewGuid();
                Assert.Equal(PolhemMessages.RoleUserUnknown, SaveFails(unknown).MessageKey);

                var empty = NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant, string.Empty);
                var blank = SaveFails(empty);
                Assert.Equal(PolhemMessages.RoleUserUnknown, blank.MessageKey);
                Assert.Equal([string.Empty], blank.MessageArguments);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The row id of another company's account is refused without naming its login id")]
        public void Save_RowIdOfAnotherCompanysAccount_DoesNotNameIt()
        {
            var dataSet = NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant, string.Empty);
            dataSet.Tables[UserTable]!.Rows[0]["user_rowid"] = s_foreignUserRowId;

            var ex = SaveFails(dataSet);

            Assert.Equal(PolhemMessages.RoleUserUnknown, ex.MessageKey);
            Assert.DoesNotContain(ForeignUser, ex.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal([s_foreignUserRowId.ToString()], ex.MessageArguments);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The row id of another company's account is refused when an own account has the same login id")]
        public void Save_RowIdOfSameLoginIdElsewhere_IsRefused()
        {
            var dataSet = NewRole(Guid.NewGuid(), $"R{RunId()}", s_readGrant, string.Empty);
            dataSet.Tables[UserTable]!.Rows[0]["user_rowid"] = s_sameIdElsewhereRowId;

            Assert.Equal(PolhemMessages.RoleUserUnknown, SaveFails(dataSet).MessageKey);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Deleting a role clears the company's permission snapshot and announces the change")]
        public void Delete_Role_InvalidatesSnapshot()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(rowId, $"R{RunId()}", s_readGrant, KnownUser) });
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

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("scope", "garbage")]
        [InlineData("action", "2x")]
        [DisplayName("Saving refuses a grant whose action or scope is text that is not a number")]
        public void Save_GrantValueThatIsNotANumber_IsRefused(string fieldName, string value)
        {
            var rowId = Guid.NewGuid();
            var dataSet = NewRole(rowId, $"R{RunId()}", s_readGrant);
            SetAsType(dataSet.Tables[GrantTable]!, fieldName, typeof(string), value);
            try
            {
                Assert.Throws<InvalidRequestValueException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));
                Assert.Null(_repository.GetData(rowId));
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A user row id sent as bytes is stored in the form the permission load reads")]
        public void Save_BinaryUserRowId_IsStoredReadable()
        {
            var rowId = Guid.NewGuid();
            var dataSet = NewRole(rowId, $"R{RunId()}", s_readGrant, KnownUser);
            SetAsType(dataSet.Tables[UserTable]!, "user_rowid", typeof(byte[]), s_knownUserRowId.ToByteArray());
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = dataSet });

                string databaseId = TestDbConventions.GetDatabaseId(DatabaseType.SQLite, "company");
                Assert.Equal("text", _fx.NewDbAccess(databaseId).ExecuteScalar(
                    "SELECT typeof(user_rowid) FROM st_user_role WHERE sys_master_rowid = {0}", rowId));
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("Saving refuses a grant or a user that comes without its role, whatever role id it claims")]
        public void Save_DetailWithoutItsRole_IsRefused(bool grant)
        {
            var dataSet = NewRole(Guid.NewGuid(), $"R{RunId()}", grant ? s_readGrant : [], grant ? [] : [KnownUser]);
            dataSet.Tables[SysProgIds.Role]!.Rows.Clear();
            var detail = dataSet.Tables[grant ? GrantTable : UserTable]!.Rows[0];
            detail["role_id"] = "ADMIN";
            detail[SysFields.MasterRowId] = Guid.Empty;
            if (!grant) { detail["user_rowid"] = s_knownUserRowId; }
            var detailRowId = ValueUtilities.CGuid(detail[SysFields.RowId]);
            try
            {
                Assert.Throws<ForbiddenException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));
            }
            finally
            {
                string databaseId = TestDbConventions.GetDatabaseId(DatabaseType.SQLite, "company");
                _fx.NewDbAccess(databaseId).ExecuteNonQuery(
                    $"DELETE FROM {(grant ? "st_role_grant" : "st_user_role")} WHERE sys_rowid = {{0}}", detailRowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a grant added to the role the same save deletes")]
        public void Save_GrantAddedToDeletedRole_IsRefused()
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(rowId, $"R{RunId()}", []) });
                var dataSet = _repository.GetData(rowId)!;
                dataSet.Tables[SysProgIds.Role]!.Rows[0].Delete();
                AddGrant(dataSet, rowId, GrantableModel, PermissionActions.Read);
                dataSet.Tables[GrantTable]!.Rows[0]["role_id"] = "ADMIN";

                Assert.Throws<ForbiddenException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));
                Assert.NotNull(_repository.GetData(rowId));
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("Saving refuses a stored role under another id, also when the payload calls that id the original one")]
        public void Save_RoleIdOfAnotherRole_IsRefused(bool modified)
        {
            var rowId = Guid.NewGuid();
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(rowId, $"R{RunId()}", s_readGrant) });
                var dataSet = _repository.GetData(rowId)!;
                var role = dataSet.Tables[SysProgIds.Role]!.Rows[0];
                role[SysFields.Id] = "ADMIN";
                role.AcceptChanges();
                if (modified) { role.SetModified(); }

                Assert.Equal(PolhemMessages.RoleIdChanged, SaveFails(dataSet).MessageKey);
            }
            finally
            {
                TryDelete(rowId);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses a role the payload calls stored but the database does not hold")]
        public void Save_StoredRoleThatDoesNotExist_IsRefused()
        {
            var dataSet = NewRole(Guid.NewGuid(), "ADMIN", s_readGrant);
            dataSet.Tables[SysProgIds.Role]!.AcceptChanges();

            Assert.Equal(PolhemMessages.SaveConcurrencyConflict, SaveFails(dataSet).MessageKey);
        }

        // Rebuilds one column with the type a payload could declare for it and sets every row's value.
        [DbTheory(DatabaseType.SQLite)]
        [InlineData(GrantTable, false)]
        [InlineData(GrantTable, true)]
        [InlineData(UserTable, false)]
        [InlineData(UserTable, true)]
        [DisplayName("Saving refuses a row of another role that the payload lists as unchanged")]
        public void Save_UnchangedRowOfAnotherRole_IsRefused(string table, bool claimed)
        {
            var (own, other) = (Guid.NewGuid(), Guid.NewGuid());
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(own, $"R{RunId()}", []) });
                CreateBo().Save(new SaveArgs { DataSet = NewRole(other, $"R{RunId()}", s_readGrant, KnownUser) });
                var dataSet = _repository.GetData(own)!;
                var foreign = _repository.GetData(other)!.Tables[table]!.Rows[0];
                if (claimed) { foreign[SysFields.MasterRowId] = dataSet.Tables[SysProgIds.Role]!.Rows[0][SysFields.RowId]; }
                foreign.AcceptChanges();
                dataSet.Tables[table]!.ImportRow(foreign);

                Assert.Throws<ForbiddenException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));

                Assert.Single(_repository.GetData(other)!.Tables[table]!.Rows);
            }
            finally
            {
                TryDelete(own);
                TryDelete(other);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving refuses to move an own grant into another role by listing it there as unchanged")]
        public void Save_OwnUnchangedRowClaimingAnotherRole_IsRefused()
        {
            var (own, other) = (Guid.NewGuid(), Guid.NewGuid());
            try
            {
                CreateBo().Save(new SaveArgs { DataSet = NewRole(own, $"R{RunId()}", s_readGrant) });
                CreateBo().Save(new SaveArgs { DataSet = NewRole(other, $"R{RunId()}", []) });
                var dataSet = _repository.GetData(own)!;
                var grant = dataSet.Tables[GrantTable]!.Rows[0];
                grant[SysFields.MasterRowId] = other;
                // Another id, so that the form stamps its own and the row is written.
                grant["role_id"] = "OTHER";
                grant.AcceptChanges();

                Assert.Throws<ForbiddenException>(() => CreateBo().Save(new SaveArgs { DataSet = dataSet }));
            }
            finally
            {
                TryDelete(own);
                TryDelete(other);
            }
        }

        private static void SetAsType(DataTable table, string fieldName, Type type, object value)
        {
            table.Columns.Remove(fieldName);
            table.Columns.Add(fieldName, type);
            foreach (DataRow row in table.Rows) { row[fieldName] = value; }
        }

        private void TryDelete(Guid rowId)
        {
            try { _repository.Delete(rowId); } catch (InvalidOperationException) { /* best effort */ }
        }
    }
}
