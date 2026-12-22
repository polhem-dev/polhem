namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of resetting a deployment operator account's password.
    /// </summary>
    public interface IResetOperatorPasswordRequest
    {
        /// <summary>
        /// Gets the operator's login id.
        /// </summary>
        string OperatorId { get; }
        /// <summary>
        /// Gets the new password.
        /// </summary>
        string Password { get; }
    }
}
