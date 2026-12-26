using Polhem.Business.System;
using Polhem.Core.Security;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    /// <content>
    /// Seeding the first administrator and the company that owns it, and the administrator role.
    /// </content>
    internal sealed partial class DatabaseInitializer
    {
        private const int MinPasswordLength = 8;

        /// <inheritdoc/>
        public AdministratorSeedResult SeedAdministrator(AdministratorSeed seed)
        {
            ArgumentNullException.ThrowIfNull(seed);

            // Sign-in reads a stored id without the spaces around it, so an id stored with them could not sign in.
            var userId = seed.UserId?.Trim() ?? string.Empty;
            var userName = string.IsNullOrWhiteSpace(seed.UserName) ? userId : seed.UserName;
            var companyName = string.IsNullOrWhiteSpace(seed.CompanyName) ? seed.CompanyId : seed.CompanyName;
            ValidateSeed(seed, userId, userName, companyName);
            var companyId = CompanyInfo.NormalizeId(seed.CompanyId);
            var companyDatabaseId = ResolveCompanyDatabase(seed.CompanyDatabaseId, companyId);

            var outcome = _repositoryFactory.Value.Create<IAdministratorSeedRepository>().SeedAdministrator(
                new AdministratorSeedRecord
                {
                    UserId = userId,
                    UserName = userName,
                    PasswordHash = PasswordHasher.HashPassword(seed.Password),
                    CompanyId = companyId,
                    CompanyName = companyName,
                    CompanyDatabaseId = companyDatabaseId,
                    DefaultCurrency = seed.DefaultCurrency,
                });

            var role = seed.AdministratorRole
                ? SeedAdministratorRole(userId, companyId, companyDatabaseId)
                : default;

            return new AdministratorSeedResult
            {
                UserCreated = outcome.UserCreated,
                CompanyCreated = outcome.CompanyCreated,
                CompanyDatabaseId = companyDatabaseId,
                AdministratorRoleCreated = role.RoleCreated,
                AdministratorRoleAssigned = role.RoleAssigned,
                AdministratorRoleGrantsAdded = role.GrantsAdded,
            };
        }

        private AdministratorRoleOutcome SeedAdministratorRole(string userId, string companyId, string companyDatabaseId)
        {
            return _repositoryFactory.Value.Create<IAdministratorSeedRepository>().SeedAdministratorRole(
                new AdministratorRoleRecord
                {
                    CompanyDatabaseId = companyDatabaseId,
                    CompanyId = companyId,
                    UserId = userId,
                    RoleId = AdministratorSeed.AdministratorRoleId,
                    RoleName = AdministratorSeed.AdministratorRoleId,
                    Grants = CompanySetup.ComposeAdministratorGrants(_defineAccess),
                });
        }

        private void ValidateSeed(AdministratorSeed seed, string userId, string userName, string companyName)
        {
            RequireText(userId, UserInfo.UserIdMaxLength, "user id", nameof(seed.UserId));
            RequireText(userName, CompanySetup.UserNameMaxLength, "user name", nameof(seed.UserName));
            RequireText(seed.CompanyId, CompanyInfo.CompanyIdMaxLength, "company id", nameof(seed.CompanyId));
            if (!CompanyInfo.IsValidId(CompanyInfo.NormalizeId(seed.CompanyId)))
            {
                throw new ArgumentException(
                    $"The company id '{seed.CompanyId}' may contain only ASCII letters and digits.", nameof(seed));
            }
            RequireText(companyName, CompanySetup.CompanyNameMaxLength, "company name", nameof(seed.CompanyName));

            // IMPORTANT: no message here may include the password, not even a prefix of it.
            if (string.IsNullOrEmpty(seed.Password) || seed.Password.Length < MinPasswordLength)
            {
                throw new ArgumentException(
                    $"The administrator password must be at least {MinPasswordLength} characters long.",
                    nameof(seed));
            }

            if (string.IsNullOrWhiteSpace(seed.DefaultCurrency))
                throw new ArgumentException("A default currency is required.", nameof(seed));

            if (!CompanySetup.IsUsableCurrency(_defineAccess, seed.DefaultCurrency))
            {
                throw new ArgumentException(
                    $"The currency '{seed.DefaultCurrency}' is not in the currency settings.", nameof(seed));
            }
        }

        private static void RequireText(string value, int maxLength, string description, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"A {description} is required.", parameterName);
            if (value.Length > maxLength)
            {
                throw new ArgumentException(
                    $"The {description} '{value}' is longer than {maxLength} characters.", parameterName);
            }
        }

        /// <summary>
        /// Returns the database item the company's data lives in.
        /// </summary>
        /// <remarks>
        /// Checked here rather than left to sign-in: a company pointing at a missing database signs in
        /// fine and then fails on the first company-scoped request, a long way from the cause.
        /// </remarks>
        private string ResolveCompanyDatabase(string requested, string companyId)
        {
            var companyDatabases = _defineAccess.GetDatabaseSettings().GetDatabaseIds(DbCategoryIds.Company);
            var resolved = ResolveCompanyDatabase(requested, companyDatabases);
            RequireGroupDatabase(resolved, companyId, companyDatabases);
            return resolved;
        }

        // A company added against the group's database mode would keep the host from starting. One that exists already is
        // only completed, so its database is not judged again.
        private void RequireGroupDatabase(string databaseId, string companyId, IReadOnlyList<string> companyDatabases)
        {
            var group = GroupDeploymentReader.Read(_defineAccess);
            if (!group.IsGroup) { return; }
            var companies = _repositoryFactory.Value.Create<ICompanyRepository>().GetCompanySummaries();
            if (companies.Any(company => string.Equals(company.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))) { return; }

            var available = CompanySetup.GetAvailableDatabases(companyDatabases, companies, group);
            if (available.Contains(databaseId, StringComparer.OrdinalIgnoreCase)) { return; }
            throw new ArgumentException(
                $"The database '{databaseId}' does not fit the group's database mode '{group.DatabaseMode}'. " +
                (available.Count == 0
                    ? $"No database item of the '{DbCategoryIds.Company}' category is left for another company."
                    : $"Use one of: {string.Join(", ", available)}."), nameof(databaseId));
        }

        private static string ResolveCompanyDatabase(string requested, IReadOnlyList<string> companyDatabases)
        {
            if (!string.IsNullOrWhiteSpace(requested))
            {
                // The settings' own spelling, which the company row then stores.
                var match = companyDatabases.FirstOrDefault(id => string.Equals(id, requested, StringComparison.OrdinalIgnoreCase));
                if (match is not null) return match;
                throw new ArgumentException(
                    $"The database '{requested}' is not a database item of the '{DbCategoryIds.Company}' category.",
                    nameof(requested));
            }

            return companyDatabases.Count switch
            {
                1 => companyDatabases[0],
                0 => throw new ArgumentException(
                    $"No database item belongs to the '{DbCategoryIds.Company}' category. Add one to the database " +
                    "settings before creating a company.", nameof(requested)),
                _ => throw new ArgumentException(
                    $"Several database items belong to the '{DbCategoryIds.Company}' category " +
                    $"({string.Join(", ", companyDatabases)}); name the one this company uses.", nameof(requested)),
            };
        }
    }
}
