using Microsoft.Extensions.Hosting;
using Polhem.Core;
using Polhem.Definition;
using Polhem.Definition.Settings;
using Polhem.Hosting.CommonDatabase;
using Polhem.Hosting.Database;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// Brings up the Polhem backend in a host built with an <see cref="IHostApplicationBuilder"/>.
    /// </summary>
    public static class PolhemHostApplicationBuilderExtensions
    {
        /// <summary>
        /// Locates the definition folder, adds the framework's default definitions it does not have yet, reads
        /// <c>SystemSettings.xml</c> (or, given a connection to the common database, the stored settings), and registers
        /// the framework with
        /// <see cref="PolhemFrameworkServiceCollectionExtensions.AddPolhemPayload"/> and
        /// <see cref="PolhemFrameworkServiceCollectionExtensions.AddPolhemFramework(Microsoft.Extensions.DependencyInjection.IServiceCollection, Polhem.Definition.Settings.BackendConfiguration, PathOptions, PolhemFrameworkOptions)"/>,
        /// taking the master key from <see cref="PolhemBackendOptions.MasterKeyProvider"/> or the
        /// <c>Polhem:MasterKeySource</c> section of the host configuration.
        /// </summary>
        /// <param name="builder">The host builder.</param>
        /// <param name="configure">Changes to the defaults of <see cref="PolhemBackendOptions"/>.</param>
        /// <returns>
        /// The paths the framework was registered with, unlike the other registration methods, which return what they
        /// extend: a host that creates or upgrades its databases at startup needs the definition folder this method found.
        /// </returns>
        /// <remarks>
        /// <para>Register the database providers and dialects before the host runs; this method does not, so a host
        /// carries only the drivers it uses. A host that reads its settings from its common database
        /// (<see cref="PolhemBackendOptions.CommonDatabase"/>) registers them before calling this method, which reads
        /// the settings through them. A host that serves the API over HTTP adds the JSON-RPC endpoint itself.</para>
        /// <para>This method initializes the process-wide <see cref="SysInfo"/> from the settings it reads, and points
        /// <c>|DataDirectory|</c> at the folder that holds the definition folder unless the host has set it already
        /// (<see cref="DataDirectory.EnsureDefault"/>).</para>
        /// </remarks>
        /// <exception cref="InvalidOperationException"><see cref="PolhemBackendOptions.DefinePath"/> is not set and no
        /// <c>Define/SystemSettings.xml</c> is found above <see cref="AppContext.BaseDirectory"/>; or
        /// <c>SystemSettings.xml</c> still sets <c>SecurityKeySettings/MasterKeySource</c>; or the
        /// <c>Polhem:MasterKeySource</c>, <c>Polhem:CommonDatabase</c>, <c>Polhem:Security</c> or
        /// <c>Polhem:ServiceSessions</c> section holds a value that is not recognized; or
        /// <c>Polhem:Security</c> is set without a common database; or, with a common database, its provider is not registered, or the stored settings hold a <c>common</c> database item, or set
        /// <c>IsDebugMode</c>, <c>AllowedTypeNamespaces</c> or <c>SecurityKeySettings/MasterKeySource</c>.</exception>
        /// <exception cref="Polhem.Definition.Storage.DefinitionNotFoundException">With a common database, the stored
        /// <c>SystemSettings</c> or <c>DatabaseSettings</c> row is missing.</exception>
        public static PathOptions AddPolhemBackend(this IHostApplicationBuilder builder, Action<PolhemBackendOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var options = new PolhemBackendOptions();
            configure?.Invoke(options);

            var commonDatabase = options.CommonDatabase
                ?? CommonDatabaseConfiguration.ResolveDatabase(builder.Configuration);
            var hostSecurity = options.HostSecurity
                ?? CommonDatabaseConfiguration.ResolveSecurity(builder.Configuration);
            if (commonDatabase is null && hostSecurity is not null)
            {
                throw new InvalidOperationException(
                    $"{CommonDatabaseConfiguration.SecuritySectionName} applies only to a host that reads its settings " +
                    $"from its common database ({CommonDatabaseConfiguration.DatabaseSectionName}). A host that reads " +
                    "them from its definition folder sets IsDebugMode and AllowedTypeNamespaces in SystemSettings.xml.");
            }

            var paths = new PathOptions
            {
                DefinePath = options.DefinePath
                    ?? (commonDatabase is null ? FindDefinePath(AppContext.BaseDirectory) : FindDefineFolder(AppContext.BaseDirectory)),
                CustomizePath = options.CustomizePath,
            };
            DataDirectory.EnsureDefault(paths.DefinePath);

            SystemSettings settings;
            CommonDatabaseSettingsStorage? commonStorage = null;
            if (commonDatabase is null)
            {
                if (options.MaterializeDefaults)
                    Defaults.MaterializeTo(paths.DefinePath, options.MaterializeOptions);
                settings = SystemSettingsLoader.Load(paths);
            }
            else
            {
                commonStorage = new CommonDatabaseSettingsStorage(commonDatabase, hostSecurity ?? new HostSecurityOptions());
                settings = commonStorage.GetSystemSettings();
                // Read now so a missing or refused row stops the host here rather than at its first connection.
                commonStorage.GetDatabaseSettings();
            }
            SysInfo.Initialize(settings.CommonConfiguration);

            builder.Services.AddPolhemPayload(settings.CommonConfiguration.ApiPayloadOptions, settings.CommonConfiguration.IsDebugMode);
            var masterKeyProvider = options.MasterKeyProvider
                ?? MasterKeyConfiguration.Resolve(builder.Configuration, paths.DefinePath);
            builder.Services.AddPolhemFramework(settings.BackendConfiguration, paths,
                new PolhemFrameworkOptions
                {
                    MasterKeyProvider = masterKeyProvider,
                    CommonDatabaseStorage = commonStorage,
                    ServiceSessionAccounts = options.ServiceSessionAccounts
                        ?? ServiceSessionConfiguration.Resolve(builder.Configuration),
                });
            return paths;
        }

        /// <summary>
        /// Returns the first <c>Define</c> folder in <paramref name="startDirectory"/> or above it, or <c>Define</c> under
        /// <paramref name="startDirectory"/> when there is none.
        /// </summary>
        internal static string FindDefineFolder(string startDirectory)
        {
            for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "Define");
                if (Directory.Exists(candidate)) return candidate;
            }
            return Path.Combine(startDirectory, "Define");
        }

        /// <summary>
        /// Returns the first <c>Define</c> folder holding a <c>SystemSettings.xml</c> in
        /// <paramref name="startDirectory"/> or above it.
        /// </summary>
        internal static string FindDefinePath(string startDirectory)
        {
            for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "Define");
                if (File.Exists(Path.Combine(candidate, "SystemSettings.xml"))) return candidate;
            }
            throw new InvalidOperationException(
                $"No Define/SystemSettings.xml was found in or above '{startDirectory}'. Set PolhemBackendOptions.DefinePath.");
        }
    }
}
