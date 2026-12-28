using Polhem.Api.Core.Messages.System;
using Polhem.Definition;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// Company management calls of <see cref="SystemApiConnector"/>. Each needs the session of a deployment operator
    /// (<see cref="OperatorLoginAsync"/>); the server refuses a session signed in to a company. Split out for file size
    /// only.
    /// </summary>
    public partial class SystemApiConnector
    {
        /// <summary>
        /// Asynchronously lists the companies, enabled and disabled alike, with the databases a new company may use.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<ListCompaniesResponse> ListCompaniesAsync(CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<ListCompaniesResponse>(SystemActions.ListCompanies, new ListCompaniesRequest(),
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously adds a company with its first administrator.
        /// </summary>
        /// <param name="request">The company and its administrator.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AddCompanyResponse> AddCompanyAsync(AddCompanyRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            return await ExecuteAsync<AddCompanyResponse>(SystemActions.AddCompany, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously changes a company's name.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        /// <param name="companyName">The new name.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<RenameCompanyResponse> RenameCompanyAsync(string companyId, string companyName,
            CancellationToken cancellationToken = default)
        {
            var request = new RenameCompanyRequest { CompanyId = companyId, CompanyName = companyName };
            return await ExecuteAsync<RenameCompanyResponse>(SystemActions.RenameCompany, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously enables or disables a company.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        /// <param name="enabled">Whether users can sign in to the company from now on.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// IMPORTANT: disabling signs every user of the company out, on every server. Disabling the head company of a group also signs
        /// its accounts out of the companies they were granted to.
        /// </remarks>
        public virtual async Task<SetCompanyEnabledResponse> SetCompanyEnabledAsync(string companyId, bool enabled,
            CancellationToken cancellationToken = default)
        {
            var request = new SetCompanyEnabledRequest { CompanyId = companyId, Enabled = enabled };
            return await ExecuteAsync<SetCompanyEnabledResponse>(SystemActions.SetCompanyEnabled, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }
}
