using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for listing the signed-in operator's external identities.
    /// </summary>
    public sealed class ListOperatorIdentitiesRequest : ApiRequest, IListOperatorIdentitiesRequest
    {
    }
}
