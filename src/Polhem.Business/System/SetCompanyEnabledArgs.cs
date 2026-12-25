using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for enabling or disabling a company.
    /// </summary>
    public sealed class SetCompanyEnabledArgs : BusinessArgs, ISetCompanyEnabledRequest
    {
        /// <summary>
        /// Gets or sets the company's id.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether users can sign in to the company from now on.
        /// </summary>
        public bool Enabled { get; set; }
    }
}
