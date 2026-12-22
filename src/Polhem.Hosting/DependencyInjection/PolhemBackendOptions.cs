using Polhem.Business.Security;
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
        /// <remarks>
        /// A host that reads its settings from its common database (<see cref="CommonDatabase"/>) has no
        /// <c>SystemSettings.xml</c> to find; it takes the first <c>Define</c> folder that exists, or <c>Define</c>
        /// under <see cref="AppContext.BaseDirectory"/>.
        /// </remarks>
        public string? DefinePath { get; set; }

        /// <summary>
        /// Gets or sets the root of the tenant customization layer (<see cref="PathOptions.CustomizePath"/>).
        /// Empty, the default, turns the layer off.
        /// </summary>
        public string CustomizePath { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the framework's default definitions that the definition folder does not have yet are
        /// written into it before the settings are read (<see cref="Defaults.MaterializeTo"/>). Files already there
        /// are left as they are. The default is <c>true</c>. A host that reads its settings from its common database
        /// does not write them: its definitions are stored in the database.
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

        /// <summary>
        /// Gets or sets the connection to the common database the host reads its settings and definitions from. It
        /// wins over the <c>Polhem:CommonDatabase</c> section of the host configuration (<c>DatabaseType</c> and
        /// <c>ConnectionString</c>); with neither, the host reads its settings from the definition folder.
        /// </summary>
        /// <remarks>
        /// With a connection, the host reads <see cref="Polhem.Definition.Settings.SystemSettings"/> and
        /// <see cref="Polhem.Definition.Settings.DatabaseSettings"/> from <c>st_define</c> before it registers its
        /// services, so every host of a deployment reads the same settings. Its definition storage is
        /// <see cref="Polhem.Db.Storage.DbDefineStorage"/>. The host stops when the stored settings are missing, hold a
        /// <c>common</c> database item, or set a value of <see cref="HostSecurity"/>.
        /// </remarks>
        public CommonDatabaseOptions? CommonDatabase { get; set; }

        /// <summary>
        /// Gets or sets the security switches of a host that reads its settings from its common database. It wins over
        /// the <c>Polhem:Security</c> section of the host configuration (<c>IsDebugMode</c>, and
        /// <c>AllowedTypeNamespaces</c> as an array or a <c>|</c>-separated string); with neither, both are off.
        /// </summary>
        /// <remarks>
        /// Only a host with a <see cref="CommonDatabase"/> reads these; one that reads its settings from the definition
        /// folder sets them in <c>SystemSettings.xml</c>, and setting them here as well stops it.
        /// </remarks>
        public HostSecurityOptions? HostSecurity { get; set; }

        /// <summary>
        /// Gets or sets the accounts <see cref="Polhem.Business.System.SystemBusinessObject.CreateSession"/> may issue a
        /// session for without a credential. It wins over the <c>Polhem:ServiceSessions</c> section of the host
        /// configuration, an array of <c>CompanyId</c> and <c>UserId</c>; with neither, every account is refused.
        /// </summary>
        /// <remarks>
        /// Give each background job an account of its own, with only the roles the job needs, and list that one.
        /// Configuration sources merge an array entry by entry, so a later source does not remove an entry of an earlier
        /// one; a list set here replaces them all.
        /// </remarks>
        public IReadOnlyList<ServiceSessionAccount>? ServiceSessionAccounts { get; set; }
    }
}
