using System.ComponentModel;
using Polhem.Core.Serialization;
using Polhem.Definition.Settings;

namespace Polhem.Definition.UnitTests.Database
{
    /// <summary>
    /// Pins that a framework table name belongs to one database scope only, in the shipped database categories and
    /// in the shipped table schema folders.
    /// </summary>
    /// <remarks>
    /// A deployment may keep several categories in one physical database (a single SQLite file, an Oracle schema).
    /// Two definitions of one table name would then upgrade the same table towards two shapes, and every start-up
    /// would find a difference again (ADR-071 decision 7).
    /// </remarks>
    public class FrameworkTableNameScopeGateTests
    {
        private const string TableSchemaFolder = "TableSchema/";
        private const string TableSchemaSuffix = ".TableSchema.xml";

        // TODO: remove `st_user` when the sign-in phase of #755 deletes the common `st_user` and registers the
        // company one. Until then the company table schema ships unregistered next to the common table.
        private static readonly string[] s_temporaryFolderOverlaps = ["st_user"];

        [Fact]
        [DisplayName("Every table registered in the shipped database categories belongs to exactly one category")]
        public void RegisteredTables_BelongToOneCategory()
        {
            using var stream = Defaults.OpenEmbedded("DbCategorySettings.xml");
            using var reader = new StreamReader(stream);
            var settings = XmlCodec.Deserialize<DbCategorySettings>(reader.ReadToEnd())!;

            var registrations = settings.Categories!
                .SelectMany(category => category.Tables!.Select(table => (table.TableName, Category: category.Id)))
                .ToList();
            var repeated = Repeated(registrations);

            Assert.NotEmpty(registrations);
            Assert.Empty(repeated);
        }

        [Fact]
        [DisplayName("Every shipped table schema name sits under one category folder, apart from the listed temporary overlaps")]
        public void TableSchemaFolders_HoldEachNameOnce()
        {
            var files = Defaults.ListEmbedded()
                .Where(path => path.StartsWith(TableSchemaFolder, StringComparison.Ordinal)
                    && path.EndsWith(TableSchemaSuffix, StringComparison.Ordinal))
                .Select(path => path[TableSchemaFolder.Length..].Split('/'))
                .Select(parts => (TableName: parts[1][..^TableSchemaSuffix.Length], Category: parts[0]))
                .ToList();
            var repeated = Repeated(files);

            Assert.NotEmpty(files);
            Assert.Equal(s_temporaryFolderOverlaps.Order(StringComparer.Ordinal), repeated.Order(StringComparer.Ordinal));
        }

        private static List<string> Repeated(IEnumerable<(string TableName, string Category)> entries)
            => entries
                .GroupBy(entry => entry.TableName, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Select(entry => entry.Category).Distinct(StringComparer.Ordinal).Count() > 1)
                .Select(group => group.Key)
                .ToList();
    }
}
