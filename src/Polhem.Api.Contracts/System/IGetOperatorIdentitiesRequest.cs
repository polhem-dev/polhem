namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of listing an operator's external identities on the host.
    /// </summary>
    public interface IGetOperatorIdentitiesRequest
    {
        /// <summary>
        /// Gets the operator's login id.
        /// </summary>
        string OperatorId { get; }
    }
}
