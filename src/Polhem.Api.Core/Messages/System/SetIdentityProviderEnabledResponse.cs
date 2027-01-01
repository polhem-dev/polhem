using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for enabling or disabling an external identity provider.
    /// </summary>
    public sealed class SetIdentityProviderEnabledResponse : ApiResponse, ISetIdentityProviderEnabledResponse
    {
    }
}
