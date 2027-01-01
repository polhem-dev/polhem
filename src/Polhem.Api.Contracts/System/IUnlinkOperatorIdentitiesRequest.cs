namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of unlinking all of an operator's external identities on the host.
    /// </summary>
    public interface IUnlinkOperatorIdentitiesRequest
    {
        /// <summary>
        /// Gets the operator's login id.
        /// </summary>
        string OperatorId { get; }
    }
}
