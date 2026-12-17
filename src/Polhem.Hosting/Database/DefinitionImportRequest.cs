using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// What <see cref="DefinitionImporter.Import"/> writes, and where.
    /// </summary>
    public sealed class DefinitionImportRequest
    {
        /// <summary>
        /// Gets or initializes the definition folder to import. It must hold <c>SystemSettings.xml</c> and
        /// <c>DatabaseSettings.xml</c>; any other definition it lacks is taken from the framework's defaults.
        /// </summary>
        public string DefinePath { get; init; } = string.Empty;

        /// <summary>
        /// Gets or initializes the connection to the common database, the one the hosts name in their
        /// <c>Polhem:CommonDatabase</c> configuration.
        /// </summary>
        public CommonDatabaseOptions? CommonDatabase { get; init; }

        /// <summary>
        /// Gets or initializes whether to compare without creating or writing anything. The default is <c>false</c>.
        /// </summary>
        public bool DryRun { get; init; }

        /// <summary>
        /// Gets or initializes whether stored <c>SystemSettings</c> and <c>DatabaseSettings</c> that differ from the
        /// folder's are replaced. The default is <c>false</c>: the import then writes nothing, since the settings of
        /// another environment would reach every host.
        /// </summary>
        public bool ReplaceSettings { get; init; }
    }
}
