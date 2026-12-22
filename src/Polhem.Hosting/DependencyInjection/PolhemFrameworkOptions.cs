using Polhem.Business.Security;
using Polhem.Definition.Security;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// Options for
    /// <see cref="PolhemFrameworkServiceCollectionExtensions.AddPolhemFramework(Microsoft.Extensions.DependencyInjection.IServiceCollection, Polhem.Definition.Settings.BackendConfiguration, Polhem.Definition.PathOptions, PolhemFrameworkOptions)"/>
    /// that come from the host rather than from <c>SystemSettings.xml</c>.
    /// </summary>
    public sealed class PolhemFrameworkOptions
    {
        /// <summary>
        /// Gets or sets where the master key comes from. <c>null</c>, the default, reads the
        /// <see cref="EnvironmentMasterKeyProvider.DefaultVariableName"/> environment variable.
        /// </summary>
        /// <remarks>
        /// The framework asks for the key once, while the services are registered, to decrypt the keys in
        /// <see cref="Polhem.Definition.Settings.SecurityKeySettings"/>.
        /// </remarks>
        public IMasterKeyProvider? MasterKeyProvider { get; set; }

        /// <summary>
        /// Gets or sets the accounts <see cref="Polhem.Business.System.SystemBusinessObject.CreateSession"/> may issue a
        /// session for without a credential. Empty, the default, refuses every account.
        /// </summary>
        public IReadOnlyList<ServiceSessionAccount> ServiceSessionAccounts { get; set; } = [];

        /// <summary>
        /// The storage of a host that reads its settings from its common database, set by
        /// <see cref="PolhemHostApplicationBuilderExtensions.AddPolhemBackend"/>; <c>null</c> reads them from the
        /// definition folder.
        /// </summary>
        internal CommonDatabase.CommonDatabaseSettingsStorage? CommonDatabaseStorage { get; set; }
    }
}
