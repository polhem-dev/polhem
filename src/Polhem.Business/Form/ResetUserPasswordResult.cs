using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Output result for setting a new password on an account of the caller's company. Carries no fields.
    /// </summary>
    public sealed class ResetUserPasswordResult : BusinessResult, IResetUserPasswordResponse
    {
    }
}
