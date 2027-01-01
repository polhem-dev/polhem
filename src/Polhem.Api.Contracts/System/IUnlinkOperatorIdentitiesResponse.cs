namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of unlinking all of an operator's external identities on the host.
    /// </summary>
    public interface IUnlinkOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets how many identities were unlinked.
        /// </summary>
        int UnlinkedCount { get; }
    }
}
