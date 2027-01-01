using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for listing the providers an operator can sign in with.
    /// </summary>
    public sealed class ListSignInProvidersRequest : ApiRequest, IListSignInProvidersRequest
    {
    }
}
