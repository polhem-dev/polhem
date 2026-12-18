using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Forms;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Definition.UnitTests.Settings
{
    /// <summary>
    /// Checks the definition folders the repository ships against the function-side permission model: every form is
    /// registered with the actions it offers, the composed permission models bind each form to the model its FormSchema
    /// names without reading <see cref="FormSchema.PermissionModelId"/> (through a member, or a model named after the
    /// ProgId), and each model can grant every action its members offer.
    /// </summary>
    public class DefineFolderPermissionBindingGateTests
    {
        private static string FolderPath(string folder)
            => Path.Combine(RepoRoot.Find(), folder.Replace('/', Path.DirectorySeparatorChar));

        private static List<FormSchema> ReadFormSchemas(string folder)
        {
            var files = Directory.GetFiles(Path.Combine(FolderPath(folder), "FormSchema"), "*.FormSchema.xml");
            Assert.NotEmpty(files);
            return files.Select(file => XmlCodec.DeserializeFromFile<FormSchema>(file)!).ToList();
        }

        private static T Read<T>(string folder, string fileName) where T : class
            => XmlCodec.DeserializeFromFile<T>(Path.Combine(FolderPath(folder), fileName))!;

        [Theory]
        [InlineData("tests/Define")]
        [InlineData("apps/Polhem.Northwind/Define")]
        [DisplayName("Every form in a definition folder is registered in ProgramSettings with the actions it offers")]
        public void FormSchemas_AreRegisteredWithActions(string folder)
        {
            var programs = Read<ProgramSettings>(folder, "ProgramSettings.xml");

            foreach (var schema in ReadFormSchemas(folder))
            {
                Assert.True(programs.Items!.Contains(schema.ProgId), $"{folder}: form '{schema.ProgId}' is not registered.");
                Assert.NotEqual(PermissionActions.None, programs.Items[schema.ProgId].Actions);
            }
        }

        [Fact]
        [DisplayName("Every framework default form is registered in the default ProgramSettings with the actions it offers, except the reserved AuditRule that startup registers")]
        public void DefaultFormSchemas_AreRegisteredWithActions()
        {
            const string folder = "src/Polhem.Definition/Defaults";
            var programs = Read<ProgramSettings>(folder, "ProgramSettings.xml");

            var forms = ReadFormSchemas(folder).Where(s => s.ProgId != SysProgIds.AuditRule).ToList();
            Assert.NotEmpty(forms);
            foreach (var schema in forms)
            {
                Assert.True(programs.Items!.Contains(schema.ProgId), $"Default form '{schema.ProgId}' is not registered.");
                Assert.NotEqual(PermissionActions.None, programs.Items[schema.ProgId].Actions);
            }
        }

        [Theory]
        [InlineData("tests/Define")]
        [InlineData("apps/Polhem.Northwind/Define")]
        [InlineData("src/Polhem.Definition/Defaults")]
        [DisplayName("The composed models bind each form to the model its FormSchema names without PermissionModelId, and the model grants every action the form offers")]
        public void ComposedModels_MatchFormSchemaBindings(string folder)
        {
            var programs = Read<ProgramSettings>(folder, "ProgramSettings.xml");
            var definition = Read<PermissionModels>(folder, "PermissionModels.xml");

            var composed = ComposedPermissionModels.Compose(programs, definition, company: null, legacyModelId: null);

            foreach (var schema in ReadFormSchemas(folder).Where(s => !string.IsNullOrEmpty(s.PermissionModelId)))
            {
                var modelId = composed.GetModelId(schema.ProgId);
                Assert.Equal(schema.PermissionModelId, modelId);
                var offered = composed.GetOfferedActions(schema.ProgId);
                Assert.Equal(offered, composed.Models.Models![modelId].Actions & offered);
            }
        }

        [Fact]
        [DisplayName("The framework default permission models list the default forms that name them as members")]
        public void DefaultPermissionModels_ListTheirForms()
        {
            const string folder = "src/Polhem.Definition/Defaults";
            var definition = Read<PermissionModels>(folder, "PermissionModels.xml");

            var bound = ReadFormSchemas(folder).Where(s => !string.IsNullOrEmpty(s.PermissionModelId)).ToList();
            Assert.NotEmpty(bound);
            foreach (var schema in bound)
            {
                var model = definition.Models![schema.PermissionModelId];
                Assert.True(model.Members?.Contains(schema.ProgId) == true,
                    $"Model '{model.ModelId}' does not list '{schema.ProgId}' as a member.");
            }
        }
    }
}
