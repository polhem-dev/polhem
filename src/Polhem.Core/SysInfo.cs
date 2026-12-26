namespace Polhem.Core
{
    /// <summary>
    /// System information; shared parameters and environment settings for both frontend and backend.
    /// </summary>
    public static class SysInfo
    {
        /// <summary>
        /// Gets the system major version number, set by <see cref="Initialize"/>.
        /// </summary>
        public static string Version { get; internal set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether debug mode is enabled.
        /// </summary>
        public static bool IsDebugMode { get; set; } = false;

        /// <summary>
        /// Gets a value indicating whether the deployment is a company group, set by <see cref="Initialize"/>.
        /// </summary>
        /// <remarks>
        /// On a client it is the answer of the server the client last initialized from, read before anyone signs in. Use
        /// it to decide what to show, never what is allowed: the server checks that itself.
        /// </remarks>
        public static bool IsGroupDeployment { get; internal set; } = false;

        /// <summary>
        /// The built-in type namespaces for JSON-RPC data transfer, always allowed whatever the configuration says.
        /// </summary>
        private static readonly string[] s_defaultAllowedTypeNamespaces =
            ["Polhem.Core", "Polhem.Definition", "Polhem.Api.Contracts", "Polhem.Api.Core", "Polhem.Business"];

        /// <summary>
        /// Backing field for <see cref="AllowedTypeNamespaces"/>.
        /// Pre-populated with the default allowed type namespaces for JSON-RPC data transfer.
        /// </summary>
        private static List<string> s_allowedTypeNamespaces = [.. s_defaultAllowedTypeNamespaces];

        /// <summary>
        /// Gets the list of type namespaces allowed for JSON-RPC data transfer (read-only).
        /// Only types in these namespaces are permitted for deserialization to ensure security.
        /// Use <see cref="Initialize"/> to configure custom namespaces.
        /// The namespaces of the framework's own wire types (its messages, definitions and business arguments) are always
        /// in the list and do not need to be specified; the framework's other assemblies are not.
        /// </summary>
        public static IReadOnlyList<string> AllowedTypeNamespaces => s_allowedTypeNamespaces;

        /// <summary>
        /// Validates whether the specified type name is in an allowed namespace.
        /// </summary>
        /// <remarks>
        /// Ordinal comparison is required here, matching the comparer used to build the set in
        /// <see cref="BuildAllowedTypeNamespaces"/>. This is a security boundary, so the outcome
        /// must not depend on the server's regional settings.
        /// </remarks>
        /// <param name="typeName">The type name to validate.</param>
        public static bool IsTypeNameAllowed(string typeName)
        {
            if (AllowedTypeNamespaces.Any(ns => typeName.StartsWith(ns + ".", StringComparison.Ordinal)))
                return true;

            return typeName == "System.Byte[]";
        }

        /// <summary>
        /// Initializes SysInfo with the provided configuration values.
        /// </summary>
        /// <param name="configuration">The configuration values for SysInfo.</param>
        public static void Initialize(ISysInfoConfiguration configuration)
        {
            Version = configuration.Version;
            IsDebugMode = configuration.IsDebugMode;
            IsGroupDeployment = configuration.IsGroupDeployment;
            s_allowedTypeNamespaces = BuildAllowedTypeNamespaces(configuration.AllowedTypeNamespaces);
        }

        /// <summary>
        /// Parse the list of allowed type namespaces (including system default and user-defined).
        /// </summary>
        /// <param name="customNamespaces">User-defined namespace string, separated by '|'.</param>
        /// <returns>List of namespaces including system default and user-defined.</returns>
        internal static List<string> BuildAllowedTypeNamespaces(string customNamespaces)
        {
            // Initialize HashSet to ensure no duplicates.
            // Use Ordinal comparison to match .NET type name semantics (case-sensitive).
            var allowed = new HashSet<string>(s_defaultAllowedTypeNamespaces, StringComparer.Ordinal);

            // User-defined namespace list (separated by '|')
            // User value may be null, empty, or contain extra separators
            if (!string.IsNullOrWhiteSpace(customNamespaces))
            {
                var parts = customNamespaces.Split('|');
                foreach (var ns in parts)
                {
                    var trimmed = ns.Trim().TrimEnd('.');
                    if (!string.IsNullOrEmpty(trimmed))
                    {
                        allowed.Add(trimmed);
                    }
                }
            }

            return allowed.ToList();
        }
    }
}
