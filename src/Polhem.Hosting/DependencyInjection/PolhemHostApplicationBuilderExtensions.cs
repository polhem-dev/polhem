using Microsoft.Extensions.Hosting;
using Polhem.Core;
using Polhem.Definition;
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
        /// <c>SystemSettings.xml</c>, and registers the framework with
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
        /// carries only the drivers it uses. A host that serves the API over HTTP adds the JSON-RPC endpoint itself.</para>
        /// <para>This method initializes the process-wide <see cref="SysInfo"/> from the settings it reads, and points
        /// <c>|DataDirectory|</c> at the folder that holds the definition folder unless the host has set it already
        /// (<see cref="DataDirectory.EnsureDefault"/>).</para>
        /// </remarks>
        /// <exception cref="InvalidOperationException"><see cref="PolhemBackendOptions.DefinePath"/> is not set and no
        /// <c>Define/SystemSettings.xml</c> is found above <see cref="AppContext.BaseDirectory"/>; or
        /// <c>SystemSettings.xml</c> still sets <c>SecurityKeySettings/MasterKeySource</c>; or the
        /// <c>Polhem:MasterKeySource</c> section holds a value that is not recognized.</exception>
        public static PathOptions AddPolhemBackend(this IHostApplicationBuilder builder, Action<PolhemBackendOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var options = new PolhemBackendOptions();
            configure?.Invoke(options);

            var paths = new PathOptions
            {
                DefinePath = options.DefinePath ?? FindDefinePath(AppContext.BaseDirectory),
                CustomizePath = options.CustomizePath,
            };
            DataDirectory.EnsureDefault(paths.DefinePath);
            if (options.MaterializeDefaults)
                Defaults.MaterializeTo(paths.DefinePath, options.MaterializeOptions);

            var settings = SystemSettingsLoader.Load(paths);
            SysInfo.Initialize(settings.CommonConfiguration);

            builder.Services.AddPolhemPayload(settings.CommonConfiguration.ApiPayloadOptions, settings.CommonConfiguration.IsDebugMode);
            var masterKeyProvider = options.MasterKeyProvider
                ?? MasterKeyConfiguration.Resolve(builder.Configuration, paths.DefinePath);
            builder.Services.AddPolhemFramework(settings.BackendConfiguration, paths,
                new PolhemFrameworkOptions { MasterKeyProvider = masterKeyProvider });
            return paths;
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
