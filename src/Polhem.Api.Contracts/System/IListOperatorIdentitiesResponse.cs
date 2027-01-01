using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of listing the signed-in operator's external identities.
    /// </summary>
    public interface IListOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets the linked identities, the oldest first.
        /// </summary>
        IReadOnlyList<OperatorIdentitySummary> Identities { get; }
    }
}
