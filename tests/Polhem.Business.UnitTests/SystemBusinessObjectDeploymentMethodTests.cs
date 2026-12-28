using System.ComponentModel;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Security;
using Polhem.Core.Exceptions;
using Polhem.Core.Serialization;
using Polhem.Definition;
using Polhem.Definition.Collections;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// The deployment-level methods of <see cref="SystemBusinessObject"/> other than those of API keys and operator
    /// accounts: which in-process caller each one accepts.
    /// </summary>
    public class SystemBusinessObjectDeploymentMethodTests : IClassFixture<PolhemTestFixture>
    {
        private const string TenantCode = "tenant-a";
        private readonly PolhemTestFixture _fx;

        public SystemBusinessObjectDeploymentMethodTests(PolhemTestFixture fx) { _fx = fx; }

        /// <summary>The methods, each with the action it asks the deployment authorization for.</summary>
        public static TheoryData<string, DeploymentAction> Methods => new()
        {
            { "SaveDefine", DeploymentAction.ManageDefinition },
            { "GetDefine", DeploymentAction.ManageDefinition },
            { "GetCustomizePluginSettings", DeploymentAction.ManageDefinition },
            { "SaveCustomizePluginSettings", DeploymentAction.ManageDefinition },
            { "UpgradeTableSchema", DeploymentAction.ManageDatabase },
            { "TestConnection", DeploymentAction.ManageDatabase },
        };

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("An in-process call without an access token runs the method and asks for no authorization")]
        public void LocalCallWithoutToken_Runs(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: false);

            caller.Invoke(method, Guid.Empty);

            Assert.Equal(method, Assert.Single(caller.Backend.Done));
            Assert.DoesNotContain(action, caller.Authorization.Asked);
        }

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("An in-process call with a signed-in operator's session runs the method")]
        public void LocalCallOfOperator_Runs(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: true);

            caller.Invoke(method, caller.SignInOperator());

            Assert.Equal(method, Assert.Single(caller.Backend.Done));
            Assert.Equal(action, Assert.Single(caller.Authorization.Asked));
        }

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("An in-process call with a company session is refused even when a replaced authorization grants it")]
        public void LocalCallOfCompanySession_Refused(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: true);

            var ex = Assert.Throws<UserMessageException>(() => caller.Invoke(method, caller.SignInCompanyUser()));

            Assert.Equal(PolhemMessages.OperatorSessionRequired, ex.MessageKey);
            Assert.Empty(caller.Backend.Done);
            Assert.DoesNotContain(action, caller.Authorization.Asked);
        }

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("An in-process call with an operator's session is refused when the deployment authorization denies the action")]
        public void LocalCallOfDeniedOperator_Refused(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: false);

            Assert.Throws<UserMessageException>(() => caller.Invoke(method, caller.SignInOperator()));

            Assert.Empty(caller.Backend.Done);
            Assert.Equal(action, Assert.Single(caller.Authorization.Asked));
        }

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("An in-process call with a disabled operator's session needs a sign-in, whatever the authorization grants")]
        public void LocalCallOfDisabledOperator_ThrowsAuthenticationRequired(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: true);

            Assert.Throws<AuthenticationRequiredException>(() => caller.Invoke(method, caller.SignInOperator(disabled: true)));

            Assert.Empty(caller.Backend.Done);
            Assert.DoesNotContain(action, caller.Authorization.Asked);
        }

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("An in-process call whose session has ended needs a sign-in")]
        public void LocalCallOfEndedSession_ThrowsAuthenticationRequired(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: true);

            Assert.Throws<AuthenticationRequiredException>(() => caller.Invoke(method, Guid.NewGuid()));
            Assert.Throws<AuthenticationRequiredException>(() => caller.Invoke(method, caller.SignInOperator(expired: true)));

            Assert.Empty(caller.Backend.Done);
            Assert.DoesNotContain(action, caller.Authorization.Asked);
        }

        [Theory]
        [MemberData(nameof(Methods))]
        [DisplayName("A remote call is refused even with an operator's session")]
        public void RemoteCallOfOperator_Refused(string method, DeploymentAction action)
        {
            var caller = new Caller(_fx, allowed: true);

            Type expected = method switch
            {
                "GetDefine" => typeof(UserMessageException),
                "UpgradeTableSchema" or "TestConnection" => typeof(UnauthorizedAccessException),
                _ => typeof(NotSupportedException),
            };

            Assert.Throws(expected, () => caller.Invoke(method, caller.SignInOperator(), isLocalCall: false));

            Assert.Empty(caller.Backend.Done);
            Assert.DoesNotContain(action, caller.Authorization.Asked);
        }

        [Fact]
        [DisplayName("An in-process company session still reads the definition types a client renders from")]
        public void GetDefine_LocalCompanySession_ReadsClientTypes()
        {
            var caller = new Caller(_fx, allowed: false);
            var bo = caller.Bo(caller.SignInCompanyUser());

            var result = bo.GetDefine(new GetDefineArgs { DefineType = DefineType.FormSchema, Keys = ["Department"] });

            Assert.False(string.IsNullOrWhiteSpace(result.Xml));
        }

        [Theory]
        [InlineData(DefineType.MenuSettings)]
        [InlineData(DefineType.CurrencySettings)]
        [InlineData(DefineType.UnitSettings)]
        [DisplayName("An in-process company session is not refused the settings a client reads")]
        public void GetDefine_LocalCompanySession_ReadsClientSettings(DefineType defineType)
        {
            var caller = new Caller(_fx, allowed: false);
            var bo = caller.Bo(caller.SignInCompanyUser());

            Assert.Null(Record.Exception(() => bo.GetDefine(new GetDefineArgs { DefineType = defineType })));
        }

        [Fact]
        [DisplayName("The API key methods refuse a disabled operator even when a replaced authorization grants it")]
        public void ApiKeyMethods_DisabledOperatorGrantedByCustomAuthorization_ThrowsAuthenticationRequired()
        {
            var caller = new Caller(_fx, allowed: true);
            var bo = caller.Bo(caller.SignInOperator(disabled: true));
            Action[] calls =
            [
                () => bo.CreateApiKey(new CreateApiKeyArgs { SysId = "never", SysName = "x" }),
                () => bo.ListApiKeys(new ListApiKeysArgs()),
                () => bo.SetApiKeyEnabled(new SetApiKeyEnabledArgs { SysId = "never", Enabled = true }),
                () => bo.SetApiKeyExpiry(new SetApiKeyExpiryArgs { SysId = "never" }),
            ];

            Assert.All(calls, call => Assert.Throws<AuthenticationRequiredException>(call));
        }

        private static Action[] CompanyCalls(SystemBusinessObject bo) =>
        [
            () => bo.ListCompanies(new ListCompaniesArgs()),
            () => bo.AddCompany(new AddCompanyArgs { CompanyId = "never", AdministratorPassword = "a long password" }),
            () => bo.RenameCompany(new RenameCompanyArgs { CompanyId = "never", CompanyName = "x" }),
            () => bo.SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = "never" }),
            () => bo.ListTenants(new ListTenantsArgs()),
            () => bo.AddTenant(new AddTenantArgs { TenantId = "never", TenantName = "x" }),
            () => bo.RenameTenant(new RenameTenantArgs { TenantId = "never", TenantName = "x" }),
            () => bo.SetTenantHeadCompany(new SetTenantHeadCompanyArgs { TenantId = "never" }),
            () => bo.SetCompanyTenant(new SetCompanyTenantArgs { CompanyId = "never", TenantId = "never" }),
        ];

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("The company methods refuse a company session and a disabled operator even when a replaced authorization grants it")]
        public void CompanyMethods_NotOperatorGrantedByCustomAuthorization_Refused(bool isLocalCall)
        {
            var caller = new Caller(_fx, allowed: true);

            Assert.All(CompanyCalls(caller.Bo(caller.SignInCompanyUser(), isLocalCall)), call =>
                Assert.Equal(PolhemMessages.OperatorSessionRequired, Assert.Throws<UserMessageException>(call).MessageKey));
            Assert.All(CompanyCalls(caller.Bo(caller.SignInOperator(disabled: true), isLocalCall)), call =>
                Assert.Throws<AuthenticationRequiredException>(call));

            Assert.DoesNotContain(DeploymentAction.ManageCompany, caller.Authorization.Asked);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("The company methods ask the deployment authorization about an operator and refuse the one it denies")]
        public void CompanyMethods_DeniedOperator_Refused(bool isLocalCall)
        {
            var caller = new Caller(_fx, allowed: false);

            var calls = CompanyCalls(caller.Bo(caller.SignInOperator(), isLocalCall));
            Assert.All(calls, call => Assert.Throws<UserMessageException>(call));

            Assert.Equal(calls.Length, caller.Authorization.Asked.Count(action => action == DeploymentAction.ManageCompany));
        }

        /// <summary>Stands in for the storage and the database behind the methods, and records which one was reached.</summary>
        private sealed class RecordingBackend : ICustomizeDefineReader, ICustomizeDefineWriter, IRepositoryFactory, IDatabaseRepository
        {
            public List<string> Done { get; } = [];

            public PluginSettings? GetCustomizePluginSettings(string customizeId)
            {
                Done.Add(nameof(GetCustomizePluginSettings));
                return null;
            }

            public void SaveCustomizePluginSettings(string customizeId, PluginSettings settings)
                => Done.Add(nameof(SaveCustomizePluginSettings));

            public bool UpgradeTableSchema(string databaseId, string categoryId, string tableName)
            {
                Done.Add(nameof(UpgradeTableSchema));
                return false;
            }

            public void TestConnection(DatabaseItem item) => Done.Add(nameof(TestConnection));

            public T Create<T>(Guid accessToken = default) where T : class => (T)(object)this;

            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => throw new NotSupportedException();

            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope)
                where T : class, IDataFormRepository
                => throw new NotSupportedException();

            public LanguageResource? GetCustomizeLanguage(string customizeId, string lang, string ns) => null;
            public ProgramSettings? GetCustomizeProgramSettings(string customizeId) => null;
            public MenuSettings? GetCustomizeMenuSettings(string customizeId) => null;
            public FormLayout? GetCustomizeFormLayout(string customizeId, string layoutId) => null;
        }

        /// <summary>Makes business objects over stubs that record what was reached.</summary>
        private sealed class Caller(PolhemTestFixture fx, bool allowed)
        {
            private readonly InMemorySessionInfoService _sessions = new();
            private readonly InMemoryOperatorInfoService _operators = new();

            public RecordingBackend Backend { get; } = new();

            public FixedDeploymentAuthorization Authorization { get; } = new(allowed);

            public Guid SignInOperator(bool disabled = false, bool expired = false)
            {
                var account = _operators.Add("ops");
                var token = SignIn(new SessionInfo
                {
                    AccessToken = Guid.NewGuid(),
                    UserId = account.OperatorId,
                    ExpiredAt = DateTime.UtcNow.AddHours(expired ? -1 : 1),
                    OperatorRowId = account.RowId,
                    // A stamp the account no longer has is what a disabled or reset account leaves behind.
                    OperatorStamp = disabled ? "ended" : account.SessionStamp,
                });
                return token;
            }

            public Guid SignInCompanyUser() => SignIn(new SessionInfo
            {
                AccessToken = Guid.NewGuid(),
                UserId = "001",
                ExpiredAt = DateTime.UtcNow.AddHours(1),
            });

            private Guid SignIn(SessionInfo session)
            {
                _sessions.Set(session);
                return session.AccessToken;
            }

            public SystemBusinessObject Bo(Guid token, bool isLocalCall = true)
            {
                var services = new TestOverrideServiceProvider(fx.Provider,
                    (typeof(ISessionInfoService), _sessions),
                    (typeof(IOperatorInfoService), _operators),
                    (typeof(IDeploymentAuthorizationService), Authorization),
                    (typeof(ICustomizeDefineReader), Backend),
                    (typeof(ICustomizeDefineWriter), Backend),
                    (typeof(IRepositoryFactory), Backend));
                // `TestBusinessObjectContext` takes the session service from the fixture, whatever the overrides hold.
                var ctx = new BusinessObjectContext
                {
                    DefineAccess = fx.GetRequiredService<IDefineAccess>(),
                    SessionInfoService = _sessions,
                    LanguageService = fx.GetRequiredService<ILanguageService>(),
                    BoFactory = fx.GetRequiredService<IBusinessObjectFactory>(),
                    Services = services,
                };
                return new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall);
            }

            public void Invoke(string method, Guid token, bool isLocalCall = true)
            {
                var bo = Bo(token, isLocalCall);
                switch (method)
                {
                    case "SaveDefine":
                        // Text that is not a definition: reaching the parser shows that the check let the call through, and
                        // nothing is written to the shared definition folder.
                        try
                        {
                            bo.SaveDefine(new SaveDefineArgs { DefineType = DefineType.DbCategorySettings, Xml = "<NotADefinition/>" });
                        }
                        catch (InvalidOperationException)
                        {
                            Backend.Done.Add(method);
                        }
                        break;
                    case "GetDefine":
                        if (bo.GetDefine(new GetDefineArgs { DefineType = DefineType.DbCategorySettings }).Xml.Length > 0)
                            Backend.Done.Add(method);
                        break;
                    case "GetCustomizePluginSettings":
                        bo.GetCustomizePluginSettings(new GetCustomizePluginSettingsArgs { CustomizeId = TenantCode });
                        break;
                    case "SaveCustomizePluginSettings":
                        bo.SaveCustomizePluginSettings(new SaveCustomizePluginSettingsArgs
                        {
                            CustomizeId = TenantCode,
                            Xml = XmlCodec.Serialize(new PluginSettings()),
                        });
                        break;
                    default:
                        bo.ExecFunc(FuncArgs(method));
                        break;
                }
            }

            private static ExecFuncArgs FuncArgs(string funcId)
            {
                var args = new ExecFuncArgs(funcId);
                args.Parameters.Add("DatabaseId", "common");
                args.Parameters.Add("CategoryId", "common");
                args.Parameters.Add("TableName", "st_session");
                args.Parameters.Add("DatabaseItem", new DatabaseItem());
                return args;
            }
        }
    }
}
