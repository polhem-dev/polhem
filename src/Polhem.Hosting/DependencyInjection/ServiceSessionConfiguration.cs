using Microsoft.Extensions.Configuration;
using Polhem.Business.Security;
using Polhem.Definition.Identity;

namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// Reads the accounts <c>CreateSession</c> may issue a session for from the <c>Polhem:ServiceSessions</c> section
    /// of the host configuration, an array of <c>CompanyId</c> and <c>UserId</c>.
    /// </summary>
    internal static class ServiceSessionConfiguration
    {
        public const string SectionName = "Polhem:ServiceSessions";

        /// <summary>
        /// Returns the listed accounts, none when the section is not set.
        /// </summary>
        /// <exception cref="InvalidOperationException">An entry does not hold a valid company id and a user id.</exception>
        public static IReadOnlyList<ServiceSessionAccount> Resolve(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            var section = configuration.GetSection(SectionName);
            if (!string.IsNullOrWhiteSpace(section.Value))
            {
                throw new InvalidOperationException(
                    $"{SectionName} must be an array of entries with CompanyId and UserId.");
            }

            var accounts = new List<ServiceSessionAccount>();
            foreach (var entry in section.GetChildren())
            {
                string? companyId = entry["CompanyId"];
                string? userId = entry["UserId"];
                if (string.IsNullOrWhiteSpace(companyId) || string.IsNullOrWhiteSpace(userId))
                {
                    throw new InvalidOperationException($"{entry.Path} needs both CompanyId and UserId.");
                }
                if (!CompanyInfo.IsValidId(CompanyInfo.NormalizeId(companyId)))
                    throw new InvalidOperationException($"{entry.Path}:CompanyId is '{companyId}', which is not a valid company id.");
                if (userId.Trim() != userId)
                    throw new InvalidOperationException($"{entry.Path}:UserId has leading or trailing whitespace.");
                accounts.Add(new ServiceSessionAccount(companyId, userId));
            }
            return accounts;
        }
    }
}
