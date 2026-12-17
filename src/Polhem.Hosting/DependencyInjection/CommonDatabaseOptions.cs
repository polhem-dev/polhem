using Microsoft.Extensions.Configuration;
using Polhem.Definition.Database;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// The connection to the common database, from which a host reads <see cref="Polhem.Definition.Settings.SystemSettings"/> and
    /// <see cref="Polhem.Definition.Settings.DatabaseSettings"/> instead of its definition folder, so that every host of a deployment reads the same
    /// settings.
    /// </summary>
    /// <remarks>
    /// The host adds this connection to the database settings it reads as the <c>common</c> item; the stored settings
    /// hold only the company and log databases. The connection string is used as it is: inject its password as a
    /// secret, the same way as the master key.
    /// </remarks>
    public sealed class CommonDatabaseOptions
    {
        /// <summary>
        /// Gets or sets the type of the common database. Its provider and dialect must be registered before
        /// <see cref="PolhemHostApplicationBuilderExtensions.AddPolhemBackend"/> runs, because the settings are read
        /// there.
        /// </summary>
        public DatabaseType DatabaseType { get; set; } = DatabaseType.SQLServer;

        /// <summary>
        /// Gets or sets the connection string of the common database.
        /// </summary>
        public string ConnectionString { get; set; } = string.Empty;

        /// <summary>
        /// Reads the <c>Polhem:CommonDatabase</c> section of a configuration, as
        /// <see cref="PolhemHostApplicationBuilderExtensions.AddPolhemBackend"/> reads it, so a tool can connect to
        /// the database its hosts use.
        /// </summary>
        /// <param name="configuration">The configuration; environment variables spell the keys
        /// <c>Polhem__CommonDatabase__DatabaseType</c> and <c>Polhem__CommonDatabase__ConnectionString</c>.</param>
        /// <returns>The connection, or <c>null</c> when the section sets neither key.</returns>
        /// <exception cref="InvalidOperationException">Only one key is set, or the database type is not recognized.</exception>
        public static CommonDatabaseOptions? FromConfiguration(IConfiguration configuration)
            => CommonDatabaseConfiguration.ResolveDatabase(configuration);
    }
}
