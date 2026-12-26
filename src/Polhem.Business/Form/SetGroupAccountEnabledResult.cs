using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Output result for turning a head-company account's access to the caller's company on or off. Carries no fields.
    /// </summary>
    public sealed class SetGroupAccountEnabledResult : BusinessResult, ISetGroupAccountEnabledResponse
    {
    }
}
