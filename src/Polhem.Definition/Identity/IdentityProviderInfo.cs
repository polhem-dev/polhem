using System.Text.RegularExpressions;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An external identity provider (<c>st_identity_provider</c> in the common database), as the server uses it.
    /// </summary>
    /// <remarks>
    /// WARNING: never send this type to a client; it holds <see cref="ProtectedClientSecret"/>.
    /// <see cref="IdentityProviderSummary"/> is the client-facing shape.
    /// <para>
    /// This is a cache-shared instance, so its properties are init-only.
    /// </para>
    /// </remarks>
    public sealed partial class IdentityProviderInfo
    {
        /// <summary>The longest provider id, in characters: the width of <c>st_identity_provider.sys_id</c>.</summary>
        public const int ProviderIdMaxLength = 20;

        /// <summary>The longest provider name, in characters: the width of <c>st_identity_provider.sys_name</c>.</summary>
        public const int ProviderNameMaxLength = 50;

        /// <summary>The longest provider address, in characters: the width of <c>st_identity_provider.issuer</c>.</summary>
        public const int IssuerMaxLength = 300;

        /// <summary>The longest client id, in characters: the width of <c>st_identity_provider.client_id</c>.</summary>
        public const int ClientIdMaxLength = 200;

        /// <summary>The longest client secret, in ASCII characters, before it is encrypted.</summary>
        public const int ClientSecretMaxLength = 500;

        /// <summary>The address of Google, the only one <see cref="IdentityProviderKind.Google"/> accepts.</summary>
        public const string GoogleIssuer = "https://accounts.google.com";

        // The tenant of personal Microsoft accounts, which `consumers` stands for. Anyone can create an account there.
        private static readonly Guid s_consumerTenant = new("9188040d-6c67-4c5b-b112-36a304b66dad");

        /// <summary>Gets the provider id: lowercase letters, digits and hyphens.</summary>
        public string ProviderId { get; init; } = string.Empty;

        /// <summary>Gets the name the sign-in page shows.</summary>
        public string ProviderName { get; init; } = string.Empty;

        /// <summary>Gets the kind of provider.</summary>
        public IdentityProviderKind Kind { get; init; }

        /// <summary>Gets the provider address, as <see cref="NormalizeIssuer"/> spells it.</summary>
        public string Issuer { get; init; } = string.Empty;

        /// <summary>Gets the client id the provider gave the deployment.</summary>
        public string ClientId { get; init; } = string.Empty;

        /// <summary>
        /// Gets the client secret as <see cref="Security.IConfigSecretProtector"/> encrypted it. It stays encrypted in the
        /// cache and is decrypted only where a request to the provider needs it.
        /// </summary>
        public string ProtectedClientSecret { get; init; } = string.Empty;

        /// <summary>Gets how the client secret is sent to the provider.</summary>
        public IdentityProviderClientAuthentication ClientAuthentication { get; init; }

        /// <summary>Gets whether the provider can be used to sign in.</summary>
        public bool Enabled { get; init; }

        /// <summary>
        /// Checks whether a text can be a provider id: 1 to <see cref="ProviderIdMaxLength"/> lowercase letters, digits and
        /// hyphens.
        /// </summary>
        /// <param name="providerId">The text to check.</param>
        /// <remarks>
        /// One spelling per id, so that a comparison that ignores case and one that does not always agree.
        /// </remarks>
        public static bool IsValidId(string? providerId)
            => providerId is { Length: > 0 and <= ProviderIdMaxLength } && IdPattern().IsMatch(providerId);

        /// <summary>
        /// Removes the spaces around a provider address and a single slash at its end, which providers write differently.
        /// </summary>
        /// <param name="issuer">The provider address, or the issuer a token names.</param>
        public static string NormalizeIssuer(string? issuer)
        {
            string value = (issuer ?? string.Empty).Trim();
            return value.EndsWith('/') ? value[..^1] : value;
        }

        /// <summary>
        /// Checks whether a provider of the given kind can have the address: an https address without user information, a
        /// query or a fragment, and for <see cref="IdentityProviderKind.MicrosoftEntra"/> or an address on its hosts one that
        /// names a single organization's tenant by its id.
        /// </summary>
        /// <param name="kind">The kind of provider.</param>
        /// <param name="issuer">The address, as <see cref="NormalizeIssuer"/> returns it.</param>
        public static bool IsValidIssuer(IdentityProviderKind kind, string? issuer)
        {
            if (issuer is not { Length: > 0 and <= IssuerMaxLength }
                || !Uri.TryCreate(issuer, UriKind.Absolute, out var uri)
                || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
                || uri.UserInfo.Length > 0 || issuer.Contains('?') || issuer.Contains('#'))
            {
                return false;
            }
            return kind switch
            {
                // The shared addresses of Entra stay refused when the kind does not say that it is Entra.
                IdentityProviderKind.OpenIdConnect => !IsEntraHost(uri.Host) || IsSingleTenantPath(uri.AbsolutePath),
                IdentityProviderKind.Google => string.Equals(issuer, GoogleIssuer, StringComparison.Ordinal),
                IdentityProviderKind.MicrosoftEntra => IsSingleTenantPath(uri.AbsolutePath),
                _ => false,
            };
        }

        private static bool IsEntraHost(string host)
            => host.EndsWith(".microsoftonline.com", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".microsoftonline.us", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".microsoftonline.cn", StringComparison.OrdinalIgnoreCase);

        private static bool IsSingleTenantPath(string path)
        {
            string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return segments.Length == 2
                && Guid.TryParseExact(segments[0], "D", out var tenant) && tenant != s_consumerTenant
                && string.Equals(segments[1], "v2.0", StringComparison.Ordinal);
        }

        [GeneratedRegex("^[a-z0-9-]+\\z", RegexOptions.None, 1000)]
        private static partial Regex IdPattern();
    }
}
