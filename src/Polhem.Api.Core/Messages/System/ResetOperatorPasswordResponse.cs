using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for setting a new password on a deployment operator account and enabling it. Carries no fields.
    /// </summary>
    public sealed class ResetOperatorPasswordResponse : ApiResponse, IResetOperatorPasswordResponse
    {
    }
}
