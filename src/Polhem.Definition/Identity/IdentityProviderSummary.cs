namespace Polhem.Definition.Identity
{
    /// <summary>
    /// One external identity provider as a deployment operator manages it. It says whether a client secret is stored, never
    /// what it is.
    /// </summary>
    public sealed class IdentityProviderSummary
    {
        /// <summary>Gets or sets the provider id.</summary>
        public string ProviderId { get; set; } = string.Empty;

        /// <summary>Gets or sets the name the sign-in page shows.</summary>
        public string ProviderName { get; set; } = string.Empty;

        /// <summary>Gets or sets the kind of provider.</summary>
        public IdentityProviderKind Kind { get; set; }

        /// <summary>Gets or sets the provider address.</summary>
        public string Issuer { get; set; } = string.Empty;

        /// <summary>Gets or sets the client id.</summary>
        public string ClientId { get; set; } = string.Empty;

        /// <summary>Gets or sets whether a client secret is stored.</summary>
        public bool HasClientSecret { get; set; }

        /// <summary>Gets or sets how the client secret is sent to the provider.</summary>
        public IdentityProviderClientAuthentication ClientAuthentication { get; set; }

        /// <summary>Gets or sets whether the provider can be used to sign in.</summary>
        public bool Enabled { get; set; }
    }
}
