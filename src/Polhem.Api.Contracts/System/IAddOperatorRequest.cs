namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of creating a deployment operator account.
    /// </summary>
    public interface IAddOperatorRequest
    {
        /// <summary>
        /// Gets the new operator's login id, unique in the deployment.
        /// </summary>
        string OperatorId { get; }
        /// <summary>
        /// Gets the operator's display name.
        /// </summary>
        string OperatorName { get; }
        /// <summary>
        /// Gets the initial password.
        /// </summary>
        string Password { get; }
    }
}
