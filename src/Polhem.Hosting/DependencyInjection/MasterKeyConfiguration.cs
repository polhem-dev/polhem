using Microsoft.Extensions.Configuration;
using Polhem.Definition.Security;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// Chooses a built-in master key provider from the <c>Polhem:MasterKeySource</c> configuration section.
    /// </summary>
    /// <remarks>
    /// The section has <c>Type</c> (<c>Environment</c> or <c>File</c>), <c>Value</c> (the variable name or the file
    /// path; empty takes the provider's default) and <c>AutoCreate</c> (<c>true</c> or <c>false</c>). A relative file
    /// path is resolved against the definition folder. The keys are read one by one, without the configuration binder,
    /// so the host does not need that package. A type name is deliberately not accepted: which code supplies the
    /// master key is decided in code, not by a setting.
    /// </remarks>
    internal static class MasterKeyConfiguration
    {
        public const string SectionName = "Polhem:MasterKeySource";

        /// <summary>
        /// Returns the provider the section describes, or <c>null</c> when the section names no type.
        /// </summary>
        /// <param name="configuration">The host configuration.</param>
        /// <param name="definePath">The definition folder, which a relative file path is resolved against.</param>
        /// <exception cref="InvalidOperationException">The section holds a value that is not recognized.</exception>
        public static IMasterKeyProvider? Resolve(IConfiguration configuration, string definePath)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            var section = configuration.GetSection(SectionName);
            string? type = section["Type"];
            string? value = section["Value"];
            if (string.IsNullOrWhiteSpace(type))
            {
                // A section with a value but no type is a mistake, not a request for the default source.
                if (!string.IsNullOrWhiteSpace(value) || !string.IsNullOrWhiteSpace(section["AutoCreate"]))
                {
                    throw new InvalidOperationException(
                        $"{SectionName} sets Value or AutoCreate without Type; set Type to Environment or File.");
                }
                return null;
            }

            bool autoCreate = ParseAutoCreate(section["AutoCreate"]);

            if (string.Equals(type, "Environment", StringComparison.OrdinalIgnoreCase))
            {
                return new EnvironmentMasterKeyProvider(
                    string.IsNullOrWhiteSpace(value) ? EnvironmentMasterKeyProvider.DefaultVariableName : value,
                    autoCreate);
            }

            if (string.Equals(type, "File", StringComparison.OrdinalIgnoreCase))
            {
                string path = string.IsNullOrWhiteSpace(value) ? FileMasterKeyProvider.DefaultFileName : value;
                return new FileMasterKeyProvider(Path.Combine(definePath, path), autoCreate);
            }

            throw new InvalidOperationException(
                $"{SectionName}:Type is '{type}'; it must be Environment or File. " +
                "Another source is supplied as an IMasterKeyProvider in the host options.");
        }

        private static bool ParseAutoCreate(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (bool.TryParse(text, out bool value)) return value;
            throw new InvalidOperationException($"{SectionName}:AutoCreate is '{text}'; it must be true or false.");
        }
    }
}
