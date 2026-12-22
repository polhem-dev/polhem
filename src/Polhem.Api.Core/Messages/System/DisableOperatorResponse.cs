using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for disabling a deployment operator account and ending its sessions. Carries no fields.
    /// </summary>
    public sealed class DisableOperatorResponse : ApiResponse, IDisableOperatorResponse
    {
    }
}
