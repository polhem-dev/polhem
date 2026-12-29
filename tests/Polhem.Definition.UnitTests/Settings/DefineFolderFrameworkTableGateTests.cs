using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Definition.UnitTests.Settings
{
    /// <summary>
    /// Checks that every definition folder the repository ships registers the framework's tables. The framework never
    /// overwrites an existing <c>DbCategorySettings.xml</c>, so a folder that commits its own copy misses a table added
    /// to the defaults later, and its database cannot be set up.
    /// </summary>
    public class DefineFolderFrameworkTableGateTests
    {
        private static DbCategorySettings Read(string defineFolder)
            => XmlCodec.DeserializeFromFile<DbCategorySettings>(Path.Combine(defineFolder, "DbCategorySettings.xml"))!;

        private static List<string> TableNames(DbCategorySettings settings)
            => settings.Categories!.SelectMany(c => c.Tables!.Select(t => $"{c.Id}/{t.TableName}")).ToList();

        [Fact]
        [DisplayName("The tutorial chapters, Northwind and the test definitions register every table of the default DbCategorySettings")]
        public void DefineFolders_RegisterEveryFrameworkTable()
        {
            var root = RepoRoot.Find();
            var expected = TableNames(Read(Path.Combine(root, "src", "Polhem.Definition", "Defaults")));
            var chapters = Directory.GetDirectories(Path.Combine(root, "samples", "Tutorial"), "Step*")
                .Select(chapter => Path.Combine(chapter, "Define"))
                .Where(folder => File.Exists(Path.Combine(folder, "DbCategorySettings.xml")))
                .ToList();
            Assert.NotEmpty(expected);
            Assert.NotEmpty(chapters);

            var missing = chapters
                .Append(Path.Combine(root, "apps", "Polhem.Northwind", "Define"))
                .Append(Path.Combine(root, "tests", "Define"))
                .SelectMany(folder => expected
                    .Except(TableNames(Read(folder)), StringComparer.OrdinalIgnoreCase)
                    .Select(table => $"{Path.GetRelativePath(root, folder)}: {table}"));

            Assert.Empty(missing);
        }
    }
}
