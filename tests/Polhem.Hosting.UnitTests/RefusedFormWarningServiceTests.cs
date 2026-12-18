using System.ComponentModel;
using Polhem.Core.Data;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Hosting.Registry;
using Polhem.ObjectCaching;
using Microsoft.Extensions.Logging;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// At startup the host names the stored forms that every call refuses because of how they are registered.
    /// </summary>
    public sealed class RefusedFormWarningServiceTests : IDisposable
    {
        private const PermissionActions Crud =
            PermissionActions.Create | PermissionActions.Read | PermissionActions.Update | PermissionActions.Delete;

        private readonly string _defineDir;
        private readonly PathOptions _paths;

        public RefusedFormWarningServiceTests()
        {
            _defineDir = Path.Combine(Path.GetTempPath(), $"polhem-refused-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_defineDir);
            _paths = new PathOptions { DefinePath = _defineDir };
        }

        public void Dispose()
        {
            try { Directory.Delete(_defineDir, recursive: true); } catch (IOException) { /* best effort */ }
        }

        [Fact]
        [DisplayName("StartAsync names a stored form that ProgramSettings does not register, and no registered form")]
        public async Task StartAsync_UnregisteredForm_IsNamed()
        {
            var access = CreateAccess();
            access.SaveFormSchema(Schema("UnlistedForm"));
            access.SaveFormSchema(Schema("ListedForm"));
            access.SaveProgramSettings(Registry(("ListedForm", Crud)));
            var logger = new ListLogger();

            await Service(access, logger).StartAsync(CancellationToken.None);

            var warning = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Warning, warning.Level);
            Assert.Contains("UnlistedForm", warning.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("ListedForm,", warning.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(": ListedForm", warning.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("StartAsync names a registered form that declares no actions")]
        public async Task StartAsync_FormWithoutActions_IsNamed()
        {
            var access = CreateAccess();
            access.SaveFormSchema(Schema("SilentForm"));
            access.SaveProgramSettings(Registry(("SilentForm", PermissionActions.None)));
            var logger = new ListLogger();

            await Service(access, logger).StartAsync(CancellationToken.None);

            var warning = Assert.Single(logger.Entries);
            Assert.Contains("declares no Actions", warning.Message, StringComparison.Ordinal);
            Assert.Contains("SilentForm", warning.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("StartAsync names a form that offers an action its declared model cannot grant, with the action and the model")]
        public async Task StartAsync_UncoveredActions_AreNamed()
        {
            var access = CreateAccess();
            access.SaveFormSchema(Schema("WideForm"));
            access.SaveProgramSettings(Registry(("WideForm", Crud)));
            var models = new PermissionModels();
            var model = models.Models!.Add("ReadOnlyModel", "Read only");
            model.Rules!.Add(PermissionActions.Read, ScopeStrategy.All);
            model.Members!.Add(new PermissionModelMember("WideForm"));
            access.SavePermissionModels(models);
            var logger = new ListLogger();

            await Service(access, logger).StartAsync(CancellationToken.None);

            var warning = Assert.Single(logger.Entries);
            Assert.Contains("WideForm", warning.Message, StringComparison.Ordinal);
            Assert.Contains("'ReadOnlyModel'", warning.Message, StringComparison.Ordinal);
            Assert.Contains("Delete", warning.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A reserved progId whose business object is not a form is not reported, stored schema or not")]
        public void FindRefusedForms_ReservedNonFormProgId_Skipped()
        {
            var access = CreateAccess();
            access.SaveFormSchema(Schema(SysProgIds.System));
            access.SaveProgramSettings(Registry());

            var found = Service(access, new ListLogger()).FindRefusedForms();

            Assert.Empty(found.Unregistered);
        }

        [Fact]
        [DisplayName("StartAsync logs nothing when every stored form is registered with actions its model can grant")]
        public async Task StartAsync_AllFormsServed_LogsNothing()
        {
            var access = CreateAccess();
            access.SaveFormSchema(Schema("GoodForm"));
            access.SaveProgramSettings(Registry(("GoodForm", Crud)));
            var logger = new ListLogger();

            await Service(access, logger).StartAsync(CancellationToken.None);

            Assert.Empty(logger.Entries);
        }

        [Fact]
        [DisplayName("StartAsync without a ProgramSettings file or any form logs nothing and does not throw")]
        public async Task StartAsync_NoRegistryFile_LogsNothing()
        {
            var logger = new ListLogger();

            var ex = await Record.ExceptionAsync(() => Service(CreateAccess(), logger).StartAsync(CancellationToken.None));

            Assert.Null(ex);
            Assert.Empty(logger.Entries);
        }

        private RefusedFormWarningService Service(CacheDefineAccess access, ListLogger logger)
            => new(access, new FileDefineStorage(_paths), logger);

        private CacheDefineAccess CreateAccess()
        {
            var storage = new FileDefineStorage(_paths);
            var cache = new CacheContainerService(storage, _paths, "unguarded_" + Guid.NewGuid().ToString("N"));
            return new CacheDefineAccess(storage, _paths, cache, Array.Empty<byte>());
        }

        private static FormSchema Schema(string progId)
        {
            var schema = new FormSchema(progId, progId) { CategoryId = "company" };
            var table = schema.Tables!.Add(progId, progId);
            table.Fields!.Add(SysFields.RowId, "Row ID", FieldDbType.Guid);
            return schema;
        }

        private static ProgramSettings Registry(params (string ProgId, PermissionActions Actions)[] items)
        {
            var settings = new ProgramSettings();
            foreach (var (progId, actions) in items)
                settings.Items!.Add(new ProgramItem(progId, progId) { Actions = actions });
            return settings;
        }

        private sealed class ListLogger : ILogger<RefusedFormWarningService>
        {
            public List<(LogLevel Level, string Message)> Entries { get; } = [];

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
                => Entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
