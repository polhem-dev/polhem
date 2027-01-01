using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for testing the address of an external identity provider.
    /// </summary>
    public sealed class TestIdentityProviderResponse : ApiResponse, ITestIdentityProviderResponse
    {
        /// <summary>
        /// Gets or sets whether the document was read and its issuer matches.
        /// </summary>
        public bool Succeeded { get; set; }

        /// <summary>
        /// Gets or sets what went wrong, in English; empty after a success.
        /// </summary>
        public string ErrorMessage { get; set; } = string.Empty;
    }
}
