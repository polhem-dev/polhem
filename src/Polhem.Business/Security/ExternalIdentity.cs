namespace Polhem.Business.Security
{
    /// <summary>
    /// Who signed in at an external identity provider.
    /// </summary>
    /// <param name="ProviderId">The id of the provider the person signed in at.</param>
    /// <param name="Issuer">The issuer of the verified ID token, or an empty string when there was none.</param>
    /// <param name="Subject">The subject the issuer gave the person. Only the two together identify someone.</param>
    /// <param name="DisplayName">A name to show. It identifies nobody: a provider may let its users change it.</param>
    public sealed record ExternalIdentity(string ProviderId, string Issuer, string Subject, string DisplayName);
}
