namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of unlinking one of the signed-in operator's external identities.
    /// </summary>
    public interface IUnlinkOperatorIdentityRequest
    {
        /// <summary>
        /// Gets the row id of the link.
        /// </summary>
        Guid IdentityRowId { get; }

        /// <summary>
        /// Gets the operator's current password.
        /// </summary>
        string CurrentPassword { get; }
    }
}
