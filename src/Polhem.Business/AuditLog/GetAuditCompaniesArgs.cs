using Polhem.Api.Contracts.AuditLog;

namespace Polhem.Business.AuditLog
{
    /// <summary>
    /// Input arguments for listing the companies whose logs a deployment operator can read.
    /// </summary>
    public sealed class GetAuditCompaniesArgs : BusinessArgs, IGetAuditCompaniesRequest
    {
    }
}
