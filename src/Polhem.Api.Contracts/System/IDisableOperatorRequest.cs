namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of disabling a deployment operator account.
    /// </summary>
    public interface IDisableOperatorRequest
    {
        /// <summary>
        /// Gets the operator's login id.
        /// </summary>
        string OperatorId { get; }
    }
}
