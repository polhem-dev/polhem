using Polhem.Api.Contracts.Form;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API response for changing which companies an account of the head company may enter. Carries no fields.
    /// </summary>
    public sealed class SetCompanyAccessResponse : ApiResponse, ISetCompanyAccessResponse
    {
    }
}
