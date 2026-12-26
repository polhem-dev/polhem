using Polhem.Api.Contracts.Form;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API response for turning a head-company account's access to the caller's company on or off. Carries no fields.
    /// </summary>
    public sealed class SetGroupAccountEnabledResponse : ApiResponse, ISetGroupAccountEnabledResponse
    {
    }
}
