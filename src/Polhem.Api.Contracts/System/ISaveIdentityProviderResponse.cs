namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of saving an external identity provider.
    /// </summary>
    public interface ISaveIdentityProviderResponse
    {
        /// <summary>
        /// Gets whether the provider was saved.
        /// </summary>
        bool Saved { get; }

        /// <summary>
        /// Gets how many linked identities may stop working; when this is not zero and nothing was saved, the caller has to confirm.
        /// </summary>
        int AffectedIdentityCount { get; }
    }
}
