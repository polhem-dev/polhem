namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// An operator's external sign-in that left for the provider and has not come back.
    /// </summary>
    /// <param name="ProviderId">The id of the provider.</param>
    /// <param name="ProviderName">The name of the provider, for display.</param>
    /// <param name="Verifier">The secret that makes the returned code usable. It must not appear in an address or a log.</param>
    internal sealed record ShellExternalSignIn(string ProviderId, string ProviderName, string Verifier);
}
