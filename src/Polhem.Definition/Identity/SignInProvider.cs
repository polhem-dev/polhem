namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An external identity provider as a sign-in page shows it, to someone who has not signed in.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: anyone can read this. Add nothing a visitor must not know, such as the address or the client id.
    /// </remarks>
    public sealed class SignInProvider
    {
        /// <summary>Gets or sets the provider id, which starts a sign-in.</summary>
        public string ProviderId { get; set; } = string.Empty;

        /// <summary>Gets or sets the name to show.</summary>
        public string ProviderName { get; set; } = string.Empty;
    }
}
