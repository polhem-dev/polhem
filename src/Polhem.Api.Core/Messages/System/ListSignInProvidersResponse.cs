using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for listing the providers an operator can sign in with.
    /// </summary>
    public sealed class ListSignInProvidersResponse : ApiResponse, IListSignInProvidersResponse
    {
        /// <summary>
        /// Gets or sets the enabled providers, in the order to show them; empty when external sign-in is not set up.
        /// </summary>
        public List<SignInProvider> Providers { get; set; } = [];

        /// <summary>
        /// Gets or sets the address the browser opens to start a sign-in; empty when external sign-in is not set up.
        /// </summary>
        public string StartUrl { get; set; } = string.Empty;

        /// <inheritdoc/>
        IReadOnlyList<SignInProvider> IListSignInProvidersResponse.Providers => Providers;
    }
}
