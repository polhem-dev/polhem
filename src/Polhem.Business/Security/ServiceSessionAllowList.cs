using Polhem.Definition.Identity;

namespace Polhem.Business.Security
{
    /// <summary>
    /// The accounts <see cref="Polhem.Business.System.SystemBusinessObject.CreateSession"/> may issue a session for
    /// without a credential. An account that is not listed is refused, so an empty list refuses every account.
    /// </summary>
    /// <remarks>
    /// The list comes from the host's own configuration and cannot change while the host runs. It is deliberately not
    /// part of the definitions, where a save would extend it.
    /// </remarks>
    public sealed class ServiceSessionAllowList
    {
        private readonly HashSet<(string CompanyId, string UserId)> _accounts = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="ServiceSessionAllowList"/> class.
        /// </summary>
        /// <param name="accounts">The accounts to list.</param>
        /// <exception cref="ArgumentException">An entry has no valid company id, or a user id that is blank or has surrounding whitespace.</exception>
        public ServiceSessionAllowList(IEnumerable<ServiceSessionAccount> accounts)
        {
            ArgumentNullException.ThrowIfNull(accounts);
            foreach (var account in accounts)
            {
                string companyId = CompanyInfo.NormalizeId(account?.CompanyId ?? string.Empty);
                // A stored id is read without surrounding whitespace, so an entry with it could never match.
                if (!CompanyInfo.IsValidId(companyId) || string.IsNullOrWhiteSpace(account?.UserId)
                    || account.UserId.Trim() != account.UserId)
                {
                    throw new ArgumentException(
                        $"A service session account needs a valid company id and a user id; got company '{account?.CompanyId}', " +
                        $"user '{account?.UserId}'.", nameof(accounts));
                }
                _accounts.Add((companyId, account.UserId));
            }
        }

        /// <summary>
        /// Gets whether a session may be issued for the account in the company.
        /// </summary>
        /// <param name="companyId">The company the session signs in to.</param>
        /// <param name="userId">The stored login id of the account.</param>
        /// <remarks>
        /// The user id is compared exactly. A database may treat ids that differ only in case as one account or as two,
        /// so pass the id of the account that was found and not the one a caller asked for.
        /// </remarks>
        public bool Contains(string companyId, string userId)
        {
            ArgumentNullException.ThrowIfNull(companyId);
            ArgumentNullException.ThrowIfNull(userId);
            return _accounts.Contains((CompanyInfo.NormalizeId(companyId), userId));
        }
    }
}
