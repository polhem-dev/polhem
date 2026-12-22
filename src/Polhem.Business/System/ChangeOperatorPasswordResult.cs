using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for changing the signed-in operator's own password. Carries no fields.
    /// </summary>
    public sealed class ChangeOperatorPasswordResult : BusinessResult, IChangeOperatorPasswordResponse
    {
    }
}
