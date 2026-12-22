namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of changing the signed-in operator's own password.
    /// </summary>
    public interface IChangeOperatorPasswordRequest
    {
        /// <summary>
        /// Gets the current password.
        /// </summary>
        string CurrentPassword { get; }
        /// <summary>
        /// Gets the new password.
        /// </summary>
        string NewPassword { get; }
    }
}
