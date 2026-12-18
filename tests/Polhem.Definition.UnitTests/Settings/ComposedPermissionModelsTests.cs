using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Settings;

namespace Polhem.Definition.UnitTests.Settings
{
    /// <summary>
    /// Tests for <see cref="ComposedPermissionModels"/>: which model controls each function, and what the
    /// composed models can be granted.
    /// </summary>
    public class ComposedPermissionModelsTests
    {
        private const PermissionActions Crud =
            PermissionActions.Create | PermissionActions.Read | PermissionActions.Update | PermissionActions.Delete;

        private static readonly string[] s_po001 = { "PO001" };
        private static readonly string[] s_p01 = { "P01" };
        private static readonly string[] s_p02 = { "P02" };
        private static readonly string[] s_p02P01 = { "P02", "P01" };
        private static readonly string[] s_p01P02 = { "P01", "P02" };

        private static ProgramSettings Programs(params (string ProgId, PermissionActions Actions)[] items)
        {
            var programs = new ProgramSettings();
            foreach (var (progId, actions) in items)
            {
                programs.Items!.Add(progId, progId + " name").Actions = actions;
            }
            return programs;
        }

        private static PermissionModel AddModel(
            PermissionModels models, string modelId, PermissionActions actions, params string[] members)
        {
            var model = models.Models!.Add(modelId, modelId + " model");
            foreach (var action in Enum.GetValues<PermissionActions>())
            {
                if (action != PermissionActions.None && actions.HasFlag(action)) { model.Rules!.Add(action); }
            }
            foreach (var progId in members) { model.Members!.Add(progId); }
            return model;
        }

        private static string[] MembersOf(ComposedPermissionModels composed, string modelId)
            => composed.Models.Models![modelId].Members!.Select(m => m.ProgId).ToArray();

        [Fact]
        [DisplayName("A function no model claims gets an implicit model named after it, grantable for what it offers")]
        public void Compose_UnclaimedProgId_GetsImplicitModel()
        {
            var programs = Programs(("PO001", PermissionActions.Read | PermissionActions.Print));

            var composed = ComposedPermissionModels.Compose(programs, new PermissionModels(), null, null);

            Assert.Equal("PO001", composed.GetModelId("PO001"));
            var model = composed.Models.Models!["PO001"];
            Assert.Equal("PO001 name", model.DisplayName);
            Assert.Equal(PermissionActions.Read | PermissionActions.Print, model.Actions);
            Assert.All(model.Rules!, rule => Assert.Equal(ScopeStrategy.Inherit, rule.Scope));
            Assert.Equal(s_po001, MembersOf(composed, "PO001"));
        }

        [Fact]
        [DisplayName("A grant on a model applies to the members that offer the action, as in the a, b, c, d example")]
        public void Compose_DefinitionMembers_GroupFunctionsUnderTheirModel()
        {
            var programs = Programs(
                ("P01", PermissionActions.Create | PermissionActions.Read),
                ("P02", PermissionActions.Update),
                ("P03", PermissionActions.Update | PermissionActions.Delete));
            var definition = new PermissionModels();
            AddModel(definition, "Order", Crud, "P01", "P02", "P03");

            var composed = ComposedPermissionModels.Compose(programs, definition, null, null);

            Assert.Equal("Order", composed.GetModelId("P01"));
            Assert.Equal("Order", composed.GetModelId("P02"));
            Assert.Equal("Order", composed.GetModelId("P03"));
            Assert.Equal(Crud, composed.Models.Models!["Order"].Actions);
            Assert.Equal(PermissionActions.Update, composed.GetOfferedActions("P02"));
            Assert.False(composed.Models.Models!.Contains("P01"));
        }

        [Fact]
        [DisplayName("A company model replaces the definition model with the same id, rules and members included")]
        public void Compose_CompanyModelWithDefinitionId_ReplacesDefinitionModel()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Read));
            var definition = new PermissionModels();
            AddModel(definition, "Order", Crud, "P01", "P02");
            var company = new PermissionModels();
            AddModel(company, "Order", PermissionActions.Read, "P01");

            var composed = ComposedPermissionModels.Compose(programs, definition, company, null);

            Assert.Equal(PermissionActions.Read, composed.Models.Models!["Order"].Actions);
            Assert.Equal(s_p01, MembersOf(composed, "Order"));
            Assert.Equal("P02", composed.GetModelId("P02"));
        }

        [Fact]
        [DisplayName("A company membership takes a function away from the definition model that lists it")]
        public void Compose_CompanyMembership_WinsOverDefinitionMembership()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Read));
            var definition = new PermissionModels();
            AddModel(definition, "Order", PermissionActions.Read, "P01", "P02");
            var company = new PermissionModels();
            AddModel(company, "Sales", PermissionActions.Read, "P02");

            var composed = ComposedPermissionModels.Compose(programs, definition, company, null);

            Assert.Equal("Sales", composed.GetModelId("P02"));
            Assert.Equal(s_p01, MembersOf(composed, "Order"));
            Assert.Equal(s_p02, MembersOf(composed, "Sales"));
        }

        [Fact]
        [DisplayName("A configured model whose id is a ProgId claims that function, so its grants keep applying")]
        public void Compose_ModelIdEqualsProgId_ClaimsThatFunction()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Read));
            var company = new PermissionModels();
            AddModel(company, "P01", PermissionActions.Read, "P02");

            var composed = ComposedPermissionModels.Compose(programs, new PermissionModels(), company, null);

            Assert.Equal("P01", composed.GetModelId("P01"));
            Assert.Equal("P01", composed.GetModelId("P02"));
            Assert.Equal(s_p02P01, MembersOf(composed, "P01"));
        }

        [Fact]
        [DisplayName("A FormSchema's model id applies only to a function that no member list claims")]
        public void Compose_LegacyModelId_AppliesOnlyToUnclaimedFunctions()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Read));
            var definition = new PermissionModels();
            AddModel(definition, "Order", PermissionActions.Read, "P01");
            AddModel(definition, "Legacy", PermissionActions.Read);

            var composed = ComposedPermissionModels.Compose(programs, definition, null, _ => "Legacy");

            Assert.Equal("Order", composed.GetModelId("P01"));
            Assert.Equal("Legacy", composed.GetModelId("P02"));
        }

        [Fact]
        [DisplayName("A declared model a FormSchema names keeps the actions it declares")]
        public void Compose_LegacyModelDeclared_KeepsDeclaredActions()
        {
            var programs = Programs(("P01", PermissionActions.Read | PermissionActions.Delete));
            var definition = new PermissionModels();
            AddModel(definition, "Order", PermissionActions.Read);

            var composed = ComposedPermissionModels.Compose(programs, definition, null, _ => "Order");

            Assert.Equal("Order", composed.GetModelId("P01"));
            Assert.Equal(PermissionActions.Read, composed.Models.Models!["Order"].Actions);
        }

        [Fact]
        [DisplayName("An undeclared model a FormSchema names is created with what its functions offer")]
        public void Compose_LegacyModelUndeclared_CreatedWithOfferedActions()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Update));

            var composed = ComposedPermissionModels.Compose(programs, new PermissionModels(), null, _ => "Order");

            Assert.Equal("Order", composed.GetModelId("P01"));
            Assert.Equal("Order", composed.GetModelId("P02"));
            Assert.Equal(PermissionActions.Read | PermissionActions.Update, composed.Models.Models!["Order"].Actions);
        }

        [Fact]
        [DisplayName("A ProgId that ProgramSettings does not register is its own model and offers nothing")]
        public void GetModelId_UnregisteredProgId_IsItsOwnModel()
        {
            var composed = ComposedPermissionModels.Compose(new ProgramSettings(), new PermissionModels(), null, null);

            Assert.Equal("X999", composed.GetModelId("X999"));
            Assert.Equal(PermissionActions.None, composed.GetOfferedActions("X999"));
        }

        [Fact]
        [DisplayName("A ProgId listed under two models belongs only to the first one")]
        public void Compose_ProgIdListedTwice_BelongsToFirstModel()
        {
            var programs = Programs(("P01", PermissionActions.Read));
            var definition = new PermissionModels();
            AddModel(definition, "First", PermissionActions.Read, "P01");
            AddModel(definition, "Second", PermissionActions.Read, "P01");

            var composed = ComposedPermissionModels.Compose(programs, definition, null, null);

            Assert.Equal("First", composed.GetModelId("P01"));
            Assert.Empty(MembersOf(composed, "Second"));
        }

        [Fact]
        [DisplayName("Composing does not change the definition or the company models it reads")]
        public void Compose_DoesNotChangeInputs()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Read));
            var definition = new PermissionModels();
            AddModel(definition, "Order", PermissionActions.Read, "P01", "P02");
            var company = new PermissionModels();
            AddModel(company, "Sales", PermissionActions.Read, "P02");
            string definitionXml = XmlCodec.Serialize(definition);
            string companyXml = XmlCodec.Serialize(company);

            ComposedPermissionModels.Compose(programs, definition, company, _ => "Legacy");

            Assert.Equal(definitionXml, XmlCodec.Serialize(definition));
            Assert.Equal(companyXml, XmlCodec.Serialize(company));
        }

        [Fact]
        [DisplayName("Model members and program actions round-trip through XML")]
        public void Xml_MembersAndActions_RoundTrip()
        {
            var definition = new PermissionModels();
            AddModel(definition, "Order", Crud, "P01", "P02");
            var programs = Programs(("P01", PermissionActions.Read | PermissionActions.Export));

            var models = XmlCodec.Deserialize<PermissionModels>(XmlCodec.Serialize(definition))!;
            var items = XmlCodec.Deserialize<ProgramSettings>(XmlCodec.Serialize(programs))!;

            Assert.Equal(s_p01P02, models.Models!["Order"].Members!.Select(m => m.ProgId));
            Assert.Equal(PermissionActions.Read | PermissionActions.Export, items.Items!["P01"].Actions);
        }

        [Fact]
        [DisplayName("A model without members and a program without actions write neither")]
        public void Xml_EmptyMembersAndNoActions_AreOmitted()
        {
            var definition = new PermissionModels();
            AddModel(definition, "Order", PermissionActions.Read);
            var programs = Programs(("P01", PermissionActions.None));

            Assert.DoesNotContain("Members", XmlCodec.Serialize(definition), StringComparison.Ordinal);
            Assert.DoesNotContain("Actions", XmlCodec.Serialize(programs), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("GetAllowedByProgId gives each function what it can be granted that the roles hold, and nothing to a refused member")]
        public void GetAllowedByProgId_IntersectsOfferedGrantableAndHeld()
        {
            var programs = Programs(
                ("P01", PermissionActions.Create | PermissionActions.Read),
                ("P02", PermissionActions.Update),
                ("P03", PermissionActions.Update | PermissionActions.Delete),
                ("P04", PermissionActions.Update | PermissionActions.Print));
            var definition = new PermissionModels();
            AddModel(definition, "Order", Crud, "P01", "P02", "P03", "P04");
            var composed = ComposedPermissionModels.Compose(programs, definition, null, null);
            var held = new Dictionary<string, PermissionActions>(StringComparer.Ordinal)
            {
                ["Order"] = PermissionActions.Read | PermissionActions.Update | PermissionActions.Print,
            };

            var allowed = composed.GetAllowedByProgId(held);

            Assert.Equal(PermissionActions.Read, allowed["P01"]);
            Assert.Equal(PermissionActions.Update, allowed["P02"]);
            Assert.Equal(PermissionActions.Update, allowed["P03"]);
            Assert.False(allowed.ContainsKey("P04"));
        }

        [Fact]
        [DisplayName("GetAllowedByProgId leaves out a function the roles hold nothing on")]
        public void GetAllowedByProgId_NothingHeld_LeavesProgIdOut()
        {
            var programs = Programs(("P01", PermissionActions.Read), ("P02", PermissionActions.Create));
            var composed = ComposedPermissionModels.Compose(programs, new PermissionModels(), null, null);
            var held = new Dictionary<string, PermissionActions>(StringComparer.Ordinal)
            {
                ["P01"] = PermissionActions.Read,
                ["P02"] = PermissionActions.Read,
            };

            var allowed = composed.GetAllowedByProgId(held);

            Assert.Equal(s_p01, allowed.Keys.ToArray());
        }
    }
}
