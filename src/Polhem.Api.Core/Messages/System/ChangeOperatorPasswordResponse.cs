using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for changing the signed-in operator's own password. Carries no fields.
    /// </summary>
    public sealed class ChangeOperatorPasswordResponse : ApiResponse, IChangeOperatorPasswordResponse
    {
    }
}
