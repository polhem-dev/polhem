using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for creating a deployment operator account.
    /// </summary>
    public sealed class AddOperatorArgs : BusinessArgs, IAddOperatorRequest
    {
        /// <summary>
        /// Gets or sets the new operator's login id, unique in the deployment.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the operator's display name.
        /// </summary>
        public string OperatorName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the initial password.
        /// </summary>
        public string Password { get; set; } = string.Empty;
    }
}
