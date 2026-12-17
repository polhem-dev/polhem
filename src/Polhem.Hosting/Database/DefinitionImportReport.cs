using Polhem.Db.Manager;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// What <see cref="DefinitionImporter.Import"/> did.
    /// </summary>
    public sealed class DefinitionImportReport
    {
        /// <summary>
        /// Gets whether the common database was created, already existed, or does not apply to its type; <c>null</c>
        /// in a dry run, which creates nothing.
        /// </summary>
        public DatabaseCreateResult? CommonDatabase { get; init; }

        /// <summary>
        /// Gets the tables the import created in the common database because they were missing: <c>st_define</c>,
        /// which holds the definitions, and <c>st_cache_notify</c>, which tells running hosts of a change. In a dry
        /// run, the tables an import would create.
        /// </summary>
        public IReadOnlyList<string> CreatedTables { get; init; } = [];

        /// <summary>
        /// Gets one entry per definition the folder holds or the framework supplies.
        /// </summary>
        public IReadOnlyList<DefinitionImportEntry> Entries { get; init; } = [];
    }
}
