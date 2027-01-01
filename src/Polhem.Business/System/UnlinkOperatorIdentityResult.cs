using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for unlinking one of the signed-in operator's external identities.
    /// </summary>
    public sealed class UnlinkOperatorIdentityResult : BusinessResult, IUnlinkOperatorIdentityResponse
    {
    }
}
