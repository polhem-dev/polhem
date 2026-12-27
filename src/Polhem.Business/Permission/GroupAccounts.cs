using Microsoft.Extensions.Logging;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// Lookups over the head-company accounts granted to other companies of a group, and the copies of those accounts in the
    /// databases of the companies (<see cref="ICompanyUserProjection"/>). Outside a group nothing is found and nothing written.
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
            => List(services, databaseId, companyId)
                .FirstOrDefault(row => string.Equals(row.Account.UserId, userId, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Lists the accounts granted to a company, the grants the company turned off included.
        /// </summary>
        /// <param name="services">Resolves the repository.</param>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company.</param>
        internal static IReadOnlyList<GroupAccountRow> List(IServiceProvider services, string databaseId, string companyId)
            => services.GetService<GroupDeployment>() is { IsGroup: true } group && !group.IsHeadCompany(companyId)
                ? Repository(services).ListGroupAccounts(databaseId, companyId)
                : [];

        /// <summary>
        /// Gets the companies an account can have sessions in: its owner, the given ones and every company it was granted to.
        /// </summary>
        /// <param name="services">Resolves the repository.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="ownerCompanyId">The company that owns the account.</param>
        /// <param name="companyIds">Other companies known already, such as the one signed in to.</param>
        /// <remarks>
        /// IMPORTANT: ask after the change that ends the sessions is stored. A company granted before that is listed here, and
        /// a sign-in to one granted later reads the account as it is now.
        /// <para>
        /// Only accounts of the head company have grants, so for any other owner the head company's database is not asked: a
        /// company maintains its own accounts also while that one is unavailable.
        /// </para>
        /// </remarks>
        internal static IReadOnlyList<string> CompaniesOf(IServiceProvider services, Guid userRowId, string ownerCompanyId, params string[] companyIds)
        {
            var granted = OwnsGrants(services, ownerCompanyId)
                ? Repository(services).ListGrants(userRowId).Select(grant => grant.CompanyId)
                : [];
            return [.. companyIds.Prepend(ownerCompanyId).Concat(granted).Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Gets the database that holds an account: that of its owner, which for a granted account can be another one than that of
        /// the company it works in.
        /// </summary>
        /// <param name="services">Resolves the owner.</param>
        /// <param name="company">The company the account works in.</param>
        /// <param name="ownerCompanyId">The company that owns the account.</param>
        /// <remarks>
        /// An owner that is gone or disabled answers with the company's own database, where nothing passes for the account: the
        /// account repository does not read a projection.
        /// </remarks>
        internal static string DatabaseOf(IServiceProvider services, CompanyInfo company, string ownerCompanyId)
            => string.IsNullOrEmpty(ownerCompanyId) || string.Equals(ownerCompanyId, company.CompanyId, StringComparison.OrdinalIgnoreCase)
                ? company.CompanyDatabaseId
                : services.GetRequiredService<ICompanyInfoService>().Get(ownerCompanyId)?.CompanyDatabaseId ?? company.CompanyDatabaseId;

        /// <summary>
        /// Brings the projections of a head-company account up to date in every other database of the group, and adds one where a
        /// company it was granted to has none.
        /// </summary>
        /// <param name="services">Resolves the repositories and the logger.</param>
        /// <param name="company">The company that owns the account; nothing is done for one that is not the head company.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <remarks>
        /// Runs after the account is stored. A database that cannot be written is logged and left out, and the others are still
        /// brought up to date: a projection only shows names, and the next sign-in or a rebuild puts it right.
        /// </remarks>
        internal static void SyncProjections(IServiceProvider services, CompanyInfo company, Guid userRowId)
        {
            if (!OwnsGrants(services, company.CompanyId)) { return; }
            Guard(services, userRowId, company.CompanyDatabaseId, () =>
            {
                var factory = services.GetRequiredService<IRepositoryFactory>();
                var projection = factory.Create<ICompanyUserProjection>();
                var granted = Repository(services).ListGrants(userRowId).Select(grant => grant.CompanyId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var databases = factory.Create<ICompanyRepository>().GetCompanySummaries()
                    .Where(item => !string.Equals(item.CompanyDatabaseId, company.CompanyDatabaseId, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(item => item.CompanyDatabaseId, StringComparer.OrdinalIgnoreCase);
                foreach (var database in databases)
                {
                    bool isGranted = database.Any(item => granted.Contains(item.CompanyId));
                    Guard(services, userRowId, database.Key,
                        () => _ = isGranted ? projection.Upsert(database.Key, userRowId) : projection.Refresh(database.Key, userRowId));
                }
            });
        }

        /// <summary>
        /// Repairs the projection of the account that has just signed in to a company it was granted to.
        /// </summary>
        /// <param name="services">Resolves the repository and the logger.</param>
        /// <param name="company">The company signed in to.</param>
        /// <param name="account">The account. One the company owns has no projection.</param>
        /// <remarks>A failure is logged and does not undo the sign-in.</remarks>
        internal static void RepairProjection(IServiceProvider services, CompanyInfo company, CompanyUserRow account)
        {
            if (string.Equals(account.OwnerCompanyId, company.CompanyId, StringComparison.OrdinalIgnoreCase)) { return; }
            Guard(services, account.RowId, company.CompanyDatabaseId, () => services.GetRequiredService<IRepositoryFactory>()
                .Create<ICompanyUserProjection>().Upsert(company.CompanyDatabaseId, account.RowId));
        }

        private static void Guard(IServiceProvider services, Guid userRowId, string databaseId, Action write)
        {
            try
            {
                write();
            }
            catch (Exception ex)
            {
                // Boundary: the account change or the sign-in is already stored, and the copy only shows names, so any failure
                // to write it is logged and the operation goes on.
                services.GetService<ILoggerFactory>()?.CreateLogger(typeof(GroupAccounts)).LogError(ex,
                    "The copy of the head company's account {UserRowId} in the database '{DatabaseId}' could not be brought up to date. " +
                    "Names shown there may be outdated until the account signs in to a company in it or its copies are rebuilt.",
                    userRowId, databaseId);
            }
        }

        // The repository answers the same; asking first saves an ordinary deployment the round trip.
        private static bool OwnsGrants(IServiceProvider services, string companyId)
            => services.GetService<GroupDeployment>() is { IsGroup: true } group && group.IsHeadCompany(companyId);

        private static ICompanyUserAccessRepository Repository(IServiceProvider services)
            => services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserAccessRepository>();
    }
}
