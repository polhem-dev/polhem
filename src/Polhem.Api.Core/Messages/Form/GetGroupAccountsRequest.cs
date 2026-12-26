using Polhem.Api.Contracts.Form;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API request for listing the head company's accounts granted to the caller's company. Carries no fields.
    /// </summary>
    public sealed class GetGroupAccountsRequest : ApiRequest, IGetGroupAccountsRequest
    {
    }
}
