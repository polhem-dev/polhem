using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for changing the signed-in company account's own password. Carries no fields.
    /// </summary>
    public sealed class ChangePasswordResult : BusinessResult, IChangePasswordResponse
    {
    }
}
