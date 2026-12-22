using Polhem.Api.Contracts.AuditLog;

namespace Polhem.Api.Core.Messages.AuditLog
{
    /// <summary>
    /// API request for the companies whose logs a deployment operator can read.
    /// </summary>
    public sealed class GetAuditCompaniesRequest : ApiRequest, IGetAuditCompaniesRequest
    {
    }
}
