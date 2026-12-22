using System.ComponentModel;
using Microsoft.Extensions.Hosting;
using Polhem.Business.Security;
using Polhem.Definition;
using Polhem.Definition.Security;
using Polhem.JsonRpc.Payload;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.UnitTests
{
    // NOTE: AddPolhemBackend initializes the process-wide SysInfo. The materialized default SystemSettings has debug
    // mode off and no allowed type namespaces, which is the state SysInfo starts in, so other tests running in
    // parallel see no change apart from SysInfo.Version, which none of them reads. It also sets the process-wide
    // DataDirectory value when nothing has set it; no test in this assembly opens a |DataDirectory| connection string.
    public sealed class PolhemHostApplicationBuilderExtensionsTests : IDisposable
    {
        private readonly string _root = Directory.CreateTempSubdirectory("polhem-backend-").FullName;

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ }
        }

        // A definition folder with the framework defaults.
        private string PrepareDefine()
        {
            var definePath = Path.Combine(_root, "Define");
            Defaults.MaterializeTo(definePath);
            return definePath;
        }

        // A builder whose configuration keeps the master key in a file the framework creates in the definition folder,
        // so the tests never set the POLHEM_MASTER_KEY environment variable of the process.
        private static HostApplicationBuilder CreateBuilder()
        {
            var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
            builder.Configuration["Polhem:MasterKeySource:Type"] = "File";
            builder.Configuration["Polhem:MasterKeySource:Value"] = "Master.key";
            builder.Configuration["Polhem:MasterKeySource:AutoCreate"] = "true";
            return builder;
        }

        [Fact]
        [DisplayName("AddPolhemBackend registers the framework and the payload options with the paths it returns")]
        public void AddPolhemBackend_ExplicitPaths_RegistersFrameworkWithThem()
        {
            var definePath = PrepareDefine();
            var customizePath = Path.Combine(_root, "Customize");
            var builder = CreateBuilder();

            var paths = builder.AddPolhemBackend(o =>
            {
                o.DefinePath = definePath;
                o.CustomizePath = customizePath;
            });

            Assert.Equal(definePath, paths.DefinePath);
            Assert.Equal(customizePath, paths.CustomizePath);
            Assert.Same(paths, builder.Services.Single(d => d.ServiceType == typeof(PathOptions)).ImplementationInstance);
            Assert.Contains(builder.Services, d => d.ServiceType == typeof(PayloadOptions));
            // The configuration section chose the file provider and resolved its relative path against the folder.
            Assert.True(File.Exists(Path.Combine(definePath, "Master.key")));
        }

        [Fact]
        [DisplayName("AddPolhemBackend prefers the MasterKeyProvider option to the configuration section")]
        public void AddPolhemBackend_ProviderOption_WinsOverConfiguration()
        {
            var definePath = PrepareDefine();
            var keyFile = Path.Combine(_root, "option.key");
            var builder = CreateBuilder();

            builder.AddPolhemBackend(o =>
            {
                o.DefinePath = definePath;
                o.MasterKeyProvider = new FileMasterKeyProvider(keyFile, autoCreate: true);
            });

            Assert.True(File.Exists(keyFile));
            Assert.False(File.Exists(Path.Combine(definePath, "Master.key")));
        }

        [Fact]
        [DisplayName("AddPolhemBackend lists the service session accounts of the configuration, or those of the option instead")]
        public void AddPolhemBackend_ServiceSessionAccounts_OptionWinsOverConfiguration()
        {
            var definePath = PrepareDefine();
            var fromSection = Build(o => o.DefinePath = definePath);
            var fromOption = Build(o =>
            {
                o.DefinePath = definePath;
                o.ServiceSessionAccounts = [];
            });

            Assert.True(fromSection.Contains("c001", "batch"));
            Assert.False(fromOption.Contains("c001", "batch"));

            static ServiceSessionAllowList Build(Action<PolhemBackendOptions> configure)
            {
                var builder = CreateBuilder();
                builder.Configuration["Polhem:ServiceSessions:0:CompanyId"] = "c001";
                builder.Configuration["Polhem:ServiceSessions:0:UserId"] = "batch";
                builder.AddPolhemBackend(configure);
                return (ServiceSessionAllowList)builder.Services
                    .Single(d => d.ServiceType == typeof(ServiceSessionAllowList)).ImplementationInstance!;
            }
        }

        [Fact]
        [DisplayName("AddPolhemBackend with an Environment section reads the variable it names")]
        public void AddPolhemBackend_EnvironmentSection_ReadsNamedVariable()
        {
            var definePath = PrepareDefine();
            var variable = $"POLHEM_TEST_MK_{Guid.NewGuid():N}";
            var builder = CreateBuilder();
            builder.Configuration["Polhem:MasterKeySource:Type"] = "Environment";
            builder.Configuration["Polhem:MasterKeySource:Value"] = variable;
            builder.Configuration["Polhem:MasterKeySource:AutoCreate"] = "false";

            var ex = Assert.Throws<InvalidOperationException>(() => builder.AddPolhemBackend(o => o.DefinePath = definePath));

            Assert.Contains(variable, ex.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("Type", "KeyVault")]
        [InlineData("AutoCreate", "yes")]
        [DisplayName("AddPolhemBackend rejects a configuration section value it does not recognize")]
        public void AddPolhemBackend_UnrecognizedSectionValue_Throws(string key, string value)
        {
            var definePath = PrepareDefine();
            var builder = CreateBuilder();
            builder.Configuration["Polhem:MasterKeySource:" + key] = value;

            var ex = Assert.Throws<InvalidOperationException>(() => builder.AddPolhemBackend(o => o.DefinePath = definePath));

            Assert.Contains("Polhem:MasterKeySource:" + key, ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("AddPolhemBackend rejects a configuration section that sets Value without Type")]
        public void AddPolhemBackend_SectionValueWithoutType_Throws()
        {
            var definePath = PrepareDefine();
            var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
            builder.Configuration["Polhem:MasterKeySource:Value"] = "Master.key";

            var ex = Assert.Throws<InvalidOperationException>(() => builder.AddPolhemBackend(o => o.DefinePath = definePath));

            Assert.Contains("without Type", ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("AddPolhemBackend refuses a SystemSettings.xml that still names a master key source")]
        public void AddPolhemBackend_SystemSettingsWithMasterKeySource_Throws()
        {
            var definePath = PrepareDefine();
            var file = Path.Combine(definePath, "SystemSettings.xml");
            File.WriteAllText(file, File.ReadAllText(file).Replace(
                "<SecurityKeySettings />",
                "<SecurityKeySettings><MasterKeySource><Type>File</Type><Value>Master.key</Value></MasterKeySource></SecurityKeySettings>",
                StringComparison.Ordinal));

            var ex = Assert.Throws<InvalidOperationException>(() =>
                CreateBuilder().AddPolhemBackend(o => o.DefinePath = definePath));

            Assert.Contains("SecurityKeySettings/MasterKeySource", ex.Message, StringComparison.Ordinal);
            Assert.Contains("Polhem:MasterKeySource", ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("AddPolhemBackend writes a framework default the definition folder does not have yet")]
        public void AddPolhemBackend_MissingDefault_IsMaterialized()
        {
            var definePath = PrepareDefine();
            var unitSettings = Path.Combine(definePath, "UnitSettings.xml");
            File.Delete(unitSettings);

            CreateBuilder().AddPolhemBackend(o =>
            {
                o.DefinePath = definePath;
            });

            Assert.True(File.Exists(unitSettings));
        }

        [Fact]
        [DisplayName("AddPolhemBackend with MaterializeDefaults off leaves a missing default missing")]
        public void AddPolhemBackend_MaterializeDefaultsOff_WritesNothing()
        {
            var definePath = PrepareDefine();
            var unitSettings = Path.Combine(definePath, "UnitSettings.xml");
            File.Delete(unitSettings);

            CreateBuilder().AddPolhemBackend(o =>
            {
                o.DefinePath = definePath;
                o.MaterializeDefaults = false;
            });

            Assert.False(File.Exists(unitSettings));
        }

        [Fact]
        [DisplayName("FindDefinePath returns the Define folder with a SystemSettings.xml above the start directory")]
        public void FindDefinePath_DefineInAncestor_ReturnsIt()
        {
            var define = Directory.CreateDirectory(Path.Combine(_root, "app", "Define")).FullName;
            File.WriteAllText(Path.Combine(define, "SystemSettings.xml"), "<SystemSettings />");
            var start = Directory.CreateDirectory(Path.Combine(_root, "app", "src", "Server", "bin")).FullName;

            Assert.Equal(define, PolhemHostApplicationBuilderExtensions.FindDefinePath(start));
        }

        [Fact]
        [DisplayName("FindDefinePath skips a Define folder without a SystemSettings.xml")]
        public void FindDefinePath_DefineWithoutSettings_IsSkipped()
        {
            Directory.CreateDirectory(Path.Combine(_root, "app", "bin", "Define"));
            var start = Directory.CreateDirectory(Path.Combine(_root, "app", "bin")).FullName;

            var ex = Record.Exception(() => PolhemHostApplicationBuilderExtensions.FindDefinePath(start));

            Assert.IsType<InvalidOperationException>(ex);
        }
    }
}
