using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// Lookups over the head-company accounts granted to other companies of a group. Outside a group whose companies share
    /// one database every one of them finds nothing (<see cref="ICompanyUserAccessRepository"/>).
    /// </summary>
    internal static class GroupAccounts
    {
        /// <summary>
        /// Finds an account granted to a company by its login id, a grant the company turned off included.
        /// </summary>
        /// <param name="services">Resolves the repository.</param>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company.</param>
        /// <param name="userId">The login id; the case of letters does not tell two ids apart.</param>
        internal static GroupAccountRow? Find(IServiceProvider services, string databaseId, string companyId, string userId)
            => HasGrants(services)
                ? Repository(services).ListGroupAccounts(databaseId, companyId)
                    .FirstOrDefault(row => string.Equals(row.Account.UserId, userId, StringComparison.OrdinalIgnoreCase))
                : null;

        /// <summary>
        /// Gets the companies an account can have sessions in: the given ones and every company it was granted to.
        /// </summary>
        /// <param name="services">Resolves the repository.</param>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="companyIds">The companies known already, such as the owner.</param>
        /// <remarks>
        /// IMPORTANT: ask after the change that ends the sessions is stored. A company granted before that is listed here, and
        /// a sign-in to one granted later reads the account as it is now.
        /// </remarks>
        internal static IReadOnlyList<string> CompaniesOf(IServiceProvider services, string databaseId, Guid userRowId, params string[] companyIds)
        {
            var granted = HasGrants(services)
                ? Repository(services).ListGrants(databaseId, userRowId).Select(grant => grant.CompanyId)
                : [];
            return [.. companyIds.Concat(granted).Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        // The repository answers the same; asking first saves an ordinary deployment the round trip.
        private static bool HasGrants(IServiceProvider services)
            => services.GetService<GroupDeployment>() is { IsGroup: true, DatabaseMode: GroupDatabaseMode.Single };

        private static ICompanyUserAccessRepository Repository(IServiceProvider services)
            => services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserAccessRepository>();
    }
}
