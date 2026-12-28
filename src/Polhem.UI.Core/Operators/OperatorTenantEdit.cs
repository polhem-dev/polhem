using Polhem.Definition.Identity;

namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// Saves the name and the head company of a tenant, which the server changes with two calls.
    /// </summary>
    /// <remarks>
    /// Only what differs is sent. The head company goes first: the server refuses it while accounts of the head company are
    /// granted to other companies, and then nothing has changed. What was saved is remembered, so saving again after the
    /// second call failed does not repeat the first. A value whose call failed is sent again whatever it is by then: when the
    /// answer was lost, the server may hold it.
    /// </remarks>
    /// <param name="tenant">The tenant as the server listed it.</param>
    internal sealed class OperatorTenantEdit(TenantSummary tenant)
    {
        private string? _savedName = tenant.TenantName ?? string.Empty;
        private string? _savedHeadCompanyId = tenant.HeadCompanyId ?? string.Empty;

        /// <summary>Sends what differs from what the server holds.</summary>
        /// <param name="tenantName">The name.</param>
        /// <param name="headCompanyId">The head company, blank for none.</param>
        /// <param name="setHeadCompany">Sets the head company.</param>
        /// <param name="rename">Changes the name.</param>
        public async Task SaveAsync(string tenantName, string headCompanyId, Func<string, Task> setHeadCompany, Func<string, Task> rename)
        {
            if (_savedHeadCompanyId is null || !OperatorTenantRules.IsSameId(headCompanyId, _savedHeadCompanyId))
            {
                _savedHeadCompanyId = null;
                await setHeadCompany(headCompanyId).ConfigureAwait(true);
                _savedHeadCompanyId = headCompanyId;
            }
            if (!string.Equals(tenantName, _savedName, StringComparison.Ordinal))
            {
                _savedName = null;
                await rename(tenantName).ConfigureAwait(true);
                _savedName = tenantName;
            }
        }
    }
}
