using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Forms;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Definition.UnitTests.Settings
{
    /// <summary>
    /// Checks the definition folders the repository ships against the function-side permission model: every form is
    /// registered with the actions it offers, and the composed permission models can grant every action each form
    /// offers.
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
        [DisplayName("Every framework default form is registered in the default ProgramSettings with the actions it offers, except the reserved AuditRule, PermissionModel, Role and User that startup registers")]
        public void DefaultFormSchemas_AreRegisteredWithActions()
        {
            const string folder = "src/Polhem.Definition/Defaults";
            var programs = Read<ProgramSettings>(folder, "ProgramSettings.xml");

            var forms = ReadFormSchemas(folder).Where(s => s.ProgId is not (SysProgIds.AuditRule or SysProgIds.PermissionModel or SysProgIds.Role or SysProgIds.User)).ToList();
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
        [DisplayName("The composed models of a definition folder can grant every action each of its forms offers")]
        public void ComposedModels_CoverEveryForm(string folder)
        {
            var programs = Read<ProgramSettings>(folder, "ProgramSettings.xml");
            var definition = Read<PermissionModels>(folder, "PermissionModels.xml");

            var composed = ComposedPermissionModels.Compose(programs, definition, company: null);

            foreach (var schema in ReadFormSchemas(folder))
            {
                Assert.True(composed.GetUncoveredActions(schema.ProgId) == PermissionActions.None,
                    $"{folder}: model '{composed.GetModelId(schema.ProgId)}' does not cover every action '{schema.ProgId}' offers.");
            }
        }

        [Theory]
        [InlineData(SysProgIds.AuditRule)]
        [InlineData(SysProgIds.PermissionModel)]
        [InlineData(SysProgIds.Role)]
        [InlineData("Department")]
        [InlineData(SysProgIds.Employee)]
        [DisplayName("The framework default permission models list the default forms that need a declared model as members")]
        public void DefaultPermissionModels_ListTheirForms(string progId)
        {
            var definition = Read<PermissionModels>("src/Polhem.Definition/Defaults", "PermissionModels.xml");

            var claimed = definition.Models!.Where(model => model.Members?.Contains(progId) == true).ToList();

            Assert.Single(claimed);
            Assert.Equal(progId, claimed[0].ModelId);
        }
    }
}
