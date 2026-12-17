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

        /// <summary>
        /// Gets the database servers and items of the folder's <see cref="Polhem.Definition.Settings.DatabaseSettings"/>
        /// whose password is not encrypted (no <c>enc:</c> prefix, or a password written into the connection string),
        /// or whose connection string cannot be read to tell, each as <c>DatabaseServer 'id'</c> or
        /// <c>DatabaseItem 'id'</c>. Imported, they are stored as they are, so anyone who can read the common database
        /// can read those passwords; a host that has a configuration key encrypts them when it saves the settings.
        /// </summary>
        public IReadOnlyList<string> UnencryptedPasswords { get; init; } = [];
    }
}
