using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.ObjectCaching.Services;

namespace Polhem.ObjectCaching.UnitTests.Services
{
    /// <summary>
    /// Tests of <see cref="PermissionModelService"/>: it composes the company's own models with the definitions,
    /// keeps the result while its inputs stay the same, and builds a new one when the snapshot or a definition
    /// changes. The definitions are served by a real <see cref="CacheDefineAccess"/> over a temp folder.
    /// </summary>
    public sealed class PermissionModelServiceTests : IDisposable
    {
        private readonly string _root;
        private readonly CacheDefineAccess _defineAccess;
        private readonly FakeRolePermissionService _roles = new();

        public PermissionModelServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), $"polhem-pm-svc-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_root);
            var paths = new PathOptions { DefinePath = _root };

            var programs = new ProgramSettings();
            programs.Items!.Add("P01", "Orders").Actions = PermissionActions.Read | PermissionActions.Update;
            programs.Items!.Add("P02", "Quotes").Actions = PermissionActions.Read;
            programs.Items!.Add("P03", "Invoices").Actions = PermissionActions.Read;
            XmlCodec.SerializeToFile(programs, paths.GetProgramSettingsFilePath());

            var definition = new PermissionModels();
            var order = definition.Models!.Add("Order", "Order");
            order.Rules!.Add(PermissionActions.Read);
            order.Rules!.Add(PermissionActions.Update);
            order.Members!.Add("P01");
            order.Members!.Add("P02");
            XmlCodec.SerializeToFile(definition, paths.GetPermissionModelsFilePath());

            XmlCodec.SerializeToFile(new FormSchema { ProgId = "P03", PermissionModelId = "Billing" },
                paths.GetFormSchemaFilePath("P03"));

            var storage = new FileDefineStorage(paths);
            // A unique cache prefix keeps these entries apart from other tests running in parallel.
            var cache = new CacheContainerService(storage, paths, Guid.NewGuid().ToString("N"));
            _defineAccess = new CacheDefineAccess(storage, paths, cache, Array.Empty<byte>());
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ }
        }

        private PermissionModelService CreateService() => new(_defineAccess, _roles);

        private static CompanyRolePermissions Snapshot(params PermissionModelMemberRow[] members)
            => new("C001", [], [],
                [new PermissionModelRow("Sales", "Sales documents")],
                [new PermissionModelRuleRow("Sales", PermissionActions.Read, ScopeStrategy.Dept)],
                members);

        [Fact]
        [DisplayName("Get returns null for a company that does not exist")]
        public void Get_UnknownCompany_ReturnsNull()
        {
            _roles.Snapshot = null;

            Assert.Null(CreateService().Get("C999"));
        }

        [Fact]
        [DisplayName("A company membership moves a function out of the definition model into the company's model")]
        public void Get_CompanyMembership_WinsOverDefinition()
        {
            _roles.Snapshot = Snapshot(new PermissionModelMemberRow("Sales", "P02"));

            var composed = CreateService().Get("C001")!;

            Assert.Equal("Order", composed.GetModelId("P01"));
            Assert.Equal("Sales", composed.GetModelId("P02"));
            var sales = composed.Models.Models!["Sales"];
            Assert.Equal("Sales documents", sales.DisplayName);
            Assert.Equal(ScopeStrategy.Dept, sales.Rules![PermissionActions.Read.ToString()].Scope);
        }

        [Fact]
        [DisplayName("A function no member list claims falls back to the model its FormSchema names")]
        public void Get_UnclaimedFunctionWithFormSchema_UsesItsPermissionModelId()
        {
            _roles.Snapshot = Snapshot();

            var composed = CreateService().Get("C001")!;

            Assert.Equal("Billing", composed.GetModelId("P03"));
        }

        [Fact]
        [DisplayName("Get returns the same result while the snapshot and the definitions are unchanged")]
        public void Get_SameInputs_ReturnsKeptResult()
        {
            _roles.Snapshot = Snapshot();
            var service = CreateService();

            Assert.Same(service.Get("C001"), service.Get("C001"));
        }

        [Fact]
        [DisplayName("A new company snapshot produces a new composition")]
        public void Get_NewSnapshot_Recomposes()
        {
            _roles.Snapshot = Snapshot();
            var service = CreateService();
            var before = service.Get("C001")!;

            _roles.Snapshot = Snapshot(new PermissionModelMemberRow("Sales", "P01"));
            var after = service.Get("C001")!;

            Assert.NotSame(before, after);
            Assert.Equal("Order", before.GetModelId("P01"));
            Assert.Equal("Sales", after.GetModelId("P01"));
        }

        [Fact]
        [DisplayName("Saving the program registry produces a new composition")]
        public void Get_ProgramSettingsSaved_Recomposes()
        {
            _roles.Snapshot = Snapshot();
            var service = CreateService();
            var before = service.Get("C001")!;

            var programs = new ProgramSettings();
            programs.Items!.Add("P04", "Receipts").Actions = PermissionActions.Read;
            _defineAccess.SaveProgramSettings(programs);
            var after = service.Get("C001")!;

            Assert.NotSame(before, after);
            Assert.Equal(PermissionActions.Read, after.GetOfferedActions("P04"));
            Assert.Equal(PermissionActions.None, before.GetOfferedActions("P04"));
        }

        private sealed class FakeRolePermissionService : IRolePermissionService
        {
            public CompanyRolePermissions? Snapshot { get; set; }
            public CompanyRolePermissions? Get(string companyId) => Snapshot;
            public void Remove(string companyId) { }
        }
    }
}
