using Polhem.Definition;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// Options for <see cref="PolhemHostApplicationBuilderExtensions.AddPolhemBackend"/>.
    /// </summary>
    public sealed class PolhemBackendOptions
    {
        /// <summary>
        /// Gets or sets the definition folder. When <c>null</c>, the first <c>Define</c> folder that holds a
        /// <c>SystemSettings.xml</c>, walking up from <see cref="AppContext.BaseDirectory"/>, is used, so the host finds
        /// the same folder whether it runs from its build output or from the solution.
        /// </summary>
        public string? DefinePath { get; set; }

        /// <summary>
        /// Gets or sets the root of the tenant customization layer (<see cref="PathOptions.CustomizePath"/>).
        /// Empty, the default, turns the layer off.
        /// </summary>
        public string CustomizePath { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the framework's default definitions that the definition folder does not have yet are
        /// written into it before the settings are read (<see cref="Defaults.MaterializeTo"/>). Files already there
        /// are left as they are. The default is <c>true</c>.
        /// </summary>
        public bool MaterializeDefaults { get; set; } = true;

        /// <summary>
        /// Gets or sets the options passed to <see cref="Defaults.MaterializeTo"/>, for example a filter that takes
        /// only some of the defaults. <c>null</c> takes them all.
        /// </summary>
        public MaterializeOptions? MaterializeOptions { get; set; }

        /// <summary>
        /// Gets or sets where the master key comes from. It wins over the <c>Polhem:MasterKeySource</c> section of the
        /// host configuration; with neither, the key is read from the
        /// <see cref="Polhem.Definition.Security.EnvironmentMasterKeyProvider.DefaultVariableName"/> environment variable.
        /// </summary>
        /// <remarks>
        /// The configuration section chooses one of the built-in providers: <c>Type</c> is <c>Environment</c> or
        /// <c>File</c>, <c>Value</c> is the variable name or the file path (a relative path is resolved against the
        /// definition folder), and <c>AutoCreate</c> creates a missing key. Any other source, such as a key vault, is an
        /// <see cref="Polhem.Definition.Security.IMasterKeyProvider"/> set here.
        /// <para>
        /// WARNING: every host of one deployment must obtain the same key, so never let a multi-host deployment create
        /// its key automatically: each host would create a different one.
        /// </para>
        /// </remarks>
        public Polhem.Definition.Security.IMasterKeyProvider? MasterKeyProvider { get; set; }
    }
}
