using Polhem.Definition;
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

        /// <summary>
        /// Gets or initializes whether the framework's default definitions fill in what the folder lacks, as a host
        /// reading its folder adds them (<see cref="Polhem.Hosting.DependencyInjection.PolhemBackendOptions.MaterializeDefaults"/>).
        /// The default is <c>true</c>.
        /// </summary>
        public bool IncludeDefaults { get; init; } = true;

        /// <summary>
        /// Gets or initializes which of the framework's default definitions are taken, as
        /// <see cref="Polhem.Hosting.DependencyInjection.PolhemBackendOptions.MaterializeOptions"/> chooses them for a
        /// host. <c>null</c> takes them all; the options' overwrite setting has no effect, since a definition of the
        /// folder always wins over a default.
        /// </summary>
        public MaterializeOptions? DefaultsOptions { get; init; }
    }
}
