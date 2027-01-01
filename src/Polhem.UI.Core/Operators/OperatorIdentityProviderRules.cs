using Polhem.Definition.Identity;

namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// How the form of an identity provider and the provider's address relate, which every shell shares. The server keeps one
    /// address for every kind; the form asks for what the provider's own administration shows.
    /// </summary>
    internal static class OperatorIdentityProviderRules
    {
        private const string EntraAuthority = "https://login.microsoftonline.com";
        private const string EntraVersion = "v2.0";

        /// <summary>The kinds, in the order of the form's choices.</summary>
        public static readonly IReadOnlyList<IdentityProviderKind> Kinds =
            [IdentityProviderKind.MicrosoftEntra, IdentityProviderKind.Google, IdentityProviderKind.OpenIdConnect];

        /// <summary>Returns the directory id in the address of a Microsoft Entra provider.</summary>
        /// <param name="issuer">The address.</param>
        /// <returns>The id, or the address itself when it has none.</returns>
        public static string ReadDirectoryId(string issuer)
            => Uri.TryCreate(issuer, UriKind.Absolute, out var uri) && uri.AbsolutePath.Trim('/').Split('/') is [var id, EntraVersion]
                ? id
                : issuer;

        /// <summary>Returns the address of a provider.</summary>
        /// <param name="kind">The kind.</param>
        /// <param name="input">The directory id of Microsoft Entra, or the address of another provider. Google has one address.</param>
        /// <param name="storedIssuer">
        /// The address the provider has now, or <c>null</c>. A provider on a national cloud of Microsoft keeps its host.
        /// </param>
        /// <returns>The address, or an empty string while the input is empty.</returns>
        public static string BuildIssuer(IdentityProviderKind kind, string? input, string? storedIssuer)
        {
            string value = input?.Trim() ?? string.Empty;
            if (kind == IdentityProviderKind.Google) { return IdentityProviderInfo.GoogleIssuer; }
            // A whole address pasted into the directory field is taken as it is, and the server checks it.
            if (kind != IdentityProviderKind.MicrosoftEntra || value.Length == 0 || value.Contains('/')) { return value; }
            string authority = storedIssuer is not null && IdentityProviderInfo.IsValidIssuer(kind, storedIssuer)
                ? new Uri(storedIssuer).GetLeftPart(UriPartial.Authority)
                : EntraAuthority;
            return $"{authority}/{value}/{EntraVersion}";
        }
    }
}
