using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Output result for changing which companies an account of the head company may enter. Carries no fields.
    /// </summary>
    public sealed class SetCompanyAccessResult : BusinessResult, ISetCompanyAccessResponse
    {
    }
}
