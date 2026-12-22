using Polhem.Api.Contracts.Form;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API response for setting a new password on an account of the caller's company. Carries no fields.
    /// </summary>
    public sealed class ResetUserPasswordResponse : ApiResponse, IResetUserPasswordResponse
    {
    }
}
