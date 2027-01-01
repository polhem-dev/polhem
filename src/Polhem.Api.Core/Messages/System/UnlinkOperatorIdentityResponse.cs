using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for unlinking one of the signed-in operator's external identities.
    /// </summary>
    public sealed class UnlinkOperatorIdentityResponse : ApiResponse, IUnlinkOperatorIdentityResponse
    {
    }
}
