using Microsoft.Extensions.Configuration;
using Polhem.Definition.Database;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// Reads the <c>Polhem:CommonDatabase</c> and <c>Polhem:Security</c> sections of the host configuration.
    /// </summary>
    internal static class CommonDatabaseConfiguration
    {
        public const string DatabaseSectionName = "Polhem:CommonDatabase";
        public const string SecuritySectionName = "Polhem:Security";

        /// <summary>
        /// Returns the common database connection, or <c>null</c> when the section is not set.
        /// </summary>
        /// <exception cref="InvalidOperationException">The section is set but incomplete or not recognized.</exception>
        public static CommonDatabaseOptions? ResolveDatabase(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            var section = configuration.GetSection(DatabaseSectionName);
            string? type = section["DatabaseType"];
            string? connectionString = section["ConnectionString"];
            if (string.IsNullOrWhiteSpace(type) && string.IsNullOrWhiteSpace(connectionString)) return null;

            if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"{DatabaseSectionName} needs both DatabaseType and ConnectionString.");
            }

            // Enum.TryParse also accepts a number, which would let a typo such as "1" name a database type.
            if (!Enum.TryParse<DatabaseType>(type, ignoreCase: true, out var databaseType)
                || !Enum.IsDefined(databaseType)
                || int.TryParse(type, out _))
            {
                throw new InvalidOperationException(
                    $"{DatabaseSectionName}:DatabaseType is '{type}'; it must be one of " +
                    $"{string.Join(", ", Enum.GetNames<DatabaseType>())}.");
            }

            return new CommonDatabaseOptions { DatabaseType = databaseType, ConnectionString = connectionString };
        }

        /// <summary>
        /// Returns the host's security switches, or <c>null</c> when the section is not set.
        /// </summary>
        /// <exception cref="InvalidOperationException">A value is not recognized.</exception>
        public static HostSecurityOptions? ResolveSecurity(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            var section = configuration.GetSection(SecuritySectionName);
            if (!section.Exists()) return null;

            var options = new HostSecurityOptions();
            string? debug = section["IsDebugMode"];
            if (!string.IsNullOrWhiteSpace(debug))
            {
                if (!bool.TryParse(debug, out bool isDebugMode))
                {
                    throw new InvalidOperationException(
                        $"{SecuritySectionName}:IsDebugMode is '{debug}'; it must be true or false.");
                }
                options.IsDebugMode = isDebugMode;
            }

            // Either an array (one namespace per element) or a single string separated by '|'.
            var namespaces = section.GetSection("AllowedTypeNamespaces");
            var elements = namespaces.GetChildren().Select(child => child.Value).Where(value => !string.IsNullOrWhiteSpace(value));
            options.AllowedTypeNamespaces = namespaces.Value is { Length: > 0 } single
                ? single
                : string.Join('|', elements);
            return options;
        }
    }
}
