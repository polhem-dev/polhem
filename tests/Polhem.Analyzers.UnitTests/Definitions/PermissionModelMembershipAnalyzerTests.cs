using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Polhem.Analyzers.Definitions;
using Polhem.Tests.Shared;

namespace Polhem.Analyzers.UnitTests.Definitions
{
    /// <summary>
    /// Tests for POLHEM2009 (a model member must be registered), POLHEM2010 (a ProgId belongs to one model) and
    /// POLHEM2011 (a function's model must cover the actions it offers).
    /// </summary>
    public class PermissionModelMembershipAnalyzerTests
    {
        private const string ProgramsPath = "Define/ProgramSettings.xml";
        private const string ModelsPath = "Define/PermissionModels.xml";

        private static string Programs(params string[] items) => $"""
            <?xml version="1.0" encoding="utf-8"?>
            <ProgramSettings>
              <Items>
                {string.Concat(items)}
              </Items>
            </ProgramSettings>
            """;

        private static string Program(string progId, string actions = "Create Read Update Delete")
            => $"""<ProgramItem ProgId="{progId}" Actions="{actions}" />""";

        private static string Models(params string[] models) => $"""
            <?xml version="1.0" encoding="utf-8"?>
            <PermissionModels>
              <Models>
                {string.Concat(models)}
              </Models>
            </PermissionModels>
            """;

        private static string Model(string modelId, string actions, params string[] members) => $"""
            <PermissionModel ModelId="{modelId}">
              <Rules>{string.Concat(actions.Split(' ').Select(a => $"<PermissionRule Action=\"{a}\" />"))}</Rules>
              <Members>{string.Concat(members.Select(m => $"<PermissionModelMember ProgId=\"{m}\" />"))}</Members>
            </PermissionModel>
            """;

        private static ImmutableArray<Diagnostic> Run(string programs, string models)
            => AnalyzerRunner.Run(new PermissionModelMembershipAnalyzer(), (ProgramsPath, programs), (ModelsPath, models));

        [Fact]
        [DisplayName("Registered members whose model covers their actions report nothing")]
        public void ConsistentDefinitions_ReportNothing()
        {
            // Act
            var diagnostics = Run(
                Programs(Program("Order"), Program("OrderLine")),
                Models(Model("Sales", "Create Read Update Delete", "Order", "OrderLine")));

            // Assert
            Assert.Empty(diagnostics);
        }

        [Fact]
        [DisplayName("A member ProgramSettings does not register reports POLHEM2009")]
        public void UnregisteredMember_ReportsPolhem2009()
        {
            // Act
            var diagnostics = Run(Programs(Program("Order")), Models(Model("Sales", "Create Read Update Delete", "Order", "Invoice")));

            // Assert
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("POLHEM2009", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            Assert.Contains("'Invoice'", message, StringComparison.Ordinal);
            Assert.Contains("register it in ProgramSettings.xml", message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A member that differs from its registration only in casing reports POLHEM2009 with the right spelling")]
        public void MemberWithWrongCasing_ReportsPolhem2009NamingRegisteredSpelling()
        {
            // Act
            var diagnostics = Run(Programs(Program("Order")), Models(Model("Sales", "Create Read Update Delete", "order")));

            // Assert
            var diagnostic = Assert.Single(diagnostics, d => d.Id == "POLHEM2009");
            Assert.Contains("change it to 'Order'", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("System")]
        [InlineData("AuditLog")]
        [InlineData("AuditRule")]
        [DisplayName("A member the framework registers at startup needs no ProgramSettings entry")]
        public void StartupRegisteredMember_ReportsNothing(string progId)
        {
            // Act
            var diagnostics = Run(Programs(Program("Order")), Models(Model("Admin", "Create Read Update Delete", progId)));

            // Assert
            Assert.Empty(diagnostics);
        }

        [Fact]
        [DisplayName("Without a ProgramSettings file, members are not reported as unregistered")]
        public void NoProgramSettings_ReportsNothing()
        {
            // Act
            var diagnostics = AnalyzerRunner.Run(
                new PermissionModelMembershipAnalyzer(),
                (ModelsPath, Models(Model("Sales", "Read", "Invoice"))));

            // Assert
            Assert.Empty(diagnostics);
        }

        [Fact]
        [DisplayName("A ProgId listed by a second model reports POLHEM2010 on the ignored membership")]
        public void MemberOfTwoModels_ReportsPolhem2010()
        {
            // Act
            var diagnostics = Run(
                Programs(Program("Order")),
                Models(Model("Sales", "Create Read Update Delete", "Order"), Model("Audit", "Create Read Update Delete", "Order")));

            // Assert
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("POLHEM2010", diagnostic.Id);
            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            Assert.Contains("model 'Audit' lists member 'Order', which model 'Sales' already lists", message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A function offering an action its model does not cover reports POLHEM2011")]
        public void UncoveredAction_ReportsPolhem2011()
        {
            // Act
            var diagnostics = Run(
                Programs(Program("Order", "Create Read Update Delete Print")),
                Models(Model("Sales", "Create Read Update Delete", "Order")));

            // Assert
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("POLHEM2011", diagnostic.Id);
            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            Assert.Contains("'Order' offers 'Print'", message, StringComparison.Ordinal);
            Assert.Contains("model 'Sales'", message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A function no model lists, with a model named after it, is checked against that model")]
        public void ModelNamedAfterProgId_ChecksThatModel()
        {
            // Act
            var diagnostics = Run(Programs(Program("Order", "Read Export")), Models(Model("order", "Read")));

            // Assert
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("POLHEM2011", diagnostic.Id);
            Assert.Contains("'Export'", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A function no model claims gets an implicit model and reports nothing")]
        public void UnclaimedFunction_ReportsNothing()
        {
            // Act
            var diagnostics = Run(Programs(Program("Order", "Read Export")), Models(Model("Sales", "Read", "Invoice")));

            // Assert
            Assert.DoesNotContain(diagnostics, d => d.Id == "POLHEM2011");
        }

        [Fact]
        [DisplayName("Only the first model kept for an id counts; a repeat that differs in casing is dropped")]
        public void RepeatedModelId_IsDropped()
        {
            // Act
            var diagnostics = Run(
                Programs(Program("Order", "Read")),
                Models(Model("Sales", "Read", "Order"), Model("SALES", "Read", "Order")));

            // Assert
            Assert.Empty(diagnostics);
        }

        [Theory]
        [InlineData("apps/Polhem.Northwind/Define")]
        [InlineData("src/Polhem.Definition/Defaults")]
        [InlineData("tests/Define")]
        [DisplayName("The shipped and sample definitions report no permission model findings")]
        public void RepositoryDefinitions_ReportNothing(string folder)
        {
            // Arrange
            var root = Path.Combine(RepoRoot.Find(), folder);
            string Read(string name) => File.ReadAllText(Path.Combine(root, name));

            // Act
            var diagnostics = Run(Read("ProgramSettings.xml"), Read("PermissionModels.xml"));

            // Assert
            Assert.Empty(diagnostics);
        }
    }
}
