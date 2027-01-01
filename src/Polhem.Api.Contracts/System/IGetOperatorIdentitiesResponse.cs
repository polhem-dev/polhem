using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of listing an operator's external identities on the host.
    /// </summary>
    public interface IGetOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets the linked identities, the oldest first.
        /// </summary>
        IReadOnlyList<OperatorIdentitySummary> Identities { get; }
    }
}
