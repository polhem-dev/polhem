using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for resetting a deployment operator account's password. Carries no fields.
    /// </summary>
    public sealed class ResetOperatorPasswordResult : BusinessResult, IResetOperatorPasswordResponse
    {
    }
}
