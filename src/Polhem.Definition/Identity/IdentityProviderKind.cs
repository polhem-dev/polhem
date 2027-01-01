namespace Polhem.Definition.Identity
{
    /// <summary>
    /// The kind of an external identity provider. Every kind signs in with OpenID Connect; the kind decides which
    /// provider addresses are accepted.
    /// </summary>
    public enum IdentityProviderKind
    {
        /// <summary>Any provider with an OpenID Connect discovery document.</summary>
        OpenIdConnect = 0,

        /// <summary>
        /// One tenant of Microsoft Entra ID. The addresses that take accounts of any tenant are refused.
        /// </summary>
        MicrosoftEntra = 1,

        /// <summary>Google.</summary>
        Google = 2
    }
}
