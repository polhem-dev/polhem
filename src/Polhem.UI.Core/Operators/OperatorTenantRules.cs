using Polhem.Definition.Identity;

namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// The rules of tenants and head companies that every shell's operator console shares.
    /// </summary>
    /// <remarks>
    /// They decide what the console shows. A deployment for one organization has a tenant as well, which the console must
    /// not mention, so none of these texts names it. What an operator may change is the server's to decide.
    /// </remarks>
    internal static class OperatorTenantRules
    {
        /// <summary>Returns whether two ids name the same tenant or company, as the server compares them.</summary>
        /// <param name="left">One id.</param>
        /// <param name="right">The other id.</param>
        /// <returns><see langword="true"/> when they are the same.</returns>
        public static bool IsSameId(string? left, string? right)
            => string.Equals(left ?? string.Empty, right ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        /// <summary>Returns the companies of a tenant.</summary>
        /// <param name="companies">Every company.</param>
        /// <param name="tenantId">The tenant's id; blank stands for no tenant, which has no companies.</param>
        /// <returns>The tenant's companies, in the order given.</returns>
        public static IReadOnlyList<CompanySummary> CompaniesOf(IEnumerable<CompanySummary> companies, string? tenantId)
            => string.IsNullOrEmpty(tenantId) ? [] : [.. companies.Where(company => IsSameId(company.TenantId, tenantId))];

        /// <summary>Returns the companies that can become the head company of a deployment for one organization.</summary>
        /// <param name="companies">Every company.</param>
        /// <returns>The companies, without one that has no tenant: the server refuses it in words about tenants.</returns>
        public static IReadOnlyList<CompanySummary> HeadCompanyCandidates(IEnumerable<CompanySummary> companies)
            => [.. companies.Where(company => !string.IsNullOrEmpty(company.TenantId))];

        /// <summary>Returns whether the tenant filter of the company list lets a company through.</summary>
        /// <param name="company">The company.</param>
        /// <param name="tenantId">The tenant filtered by; blank lets every company through, those without a tenant included.</param>
        /// <returns><see langword="true"/> when the company is listed.</returns>
        public static bool MatchesTenant(CompanySummary company, string? tenantId)
            => string.IsNullOrEmpty(tenantId) || IsSameId(company.TenantId, tenantId);

        /// <summary>Returns whether the tenant filter hides a company that was not there before.</summary>
        /// <param name="before">The companies before one was added.</param>
        /// <param name="after">The companies now.</param>
        /// <param name="tenantId">The tenant filtered by, blank for every tenant.</param>
        /// <returns><see langword="true"/> when a new company is not listed.</returns>
        public static bool HidesNewCompany(IReadOnlyList<CompanySummary> before, IEnumerable<CompanySummary> after, string? tenantId)
            => after.Any(company => !MatchesTenant(company, tenantId) && !before.Any(known => IsSameId(known.CompanyId, company.CompanyId)));

        /// <summary>Returns the text that names a tenant or a company where one is chosen.</summary>
        /// <param name="id">The id.</param>
        /// <param name="name">The name.</param>
        /// <returns>The id and the name, or the id alone without a name.</returns>
        public static string Describe(string id, string? name) => string.IsNullOrWhiteSpace(name) ? id : $"{id} – {name}";

        /// <summary>Returns the tenants to choose from.</summary>
        /// <param name="tenants">Every tenant.</param>
        /// <returns>The id and the text of each tenant.</returns>
        public static IReadOnlyList<KeyValuePair<string, string>> TenantChoices(IEnumerable<TenantSummary> tenants)
            => [.. tenants.Select(tenant => KeyValuePair.Create(tenant.TenantId, Describe(tenant.TenantId, tenant.TenantName)))];

        /// <summary>Returns the head companies to choose from.</summary>
        /// <param name="companies">The companies that can be the head company.</param>
        /// <param name="headCompanyId">The head company now, blank without one.</param>
        /// <param name="noneText">The text of having no head company.</param>
        /// <returns>
        /// The id and the text of each choice, the first with an empty id. A head company missing from
        /// <paramref name="companies"/> is offered by its id, so a dialog never shows another choice in its place.
        /// </returns>
        public static IReadOnlyList<KeyValuePair<string, string>> HeadCompanyChoices(IReadOnlyList<CompanySummary> companies,
            string headCompanyId, string noneText)
        {
            List<KeyValuePair<string, string>> choices = [KeyValuePair.Create(string.Empty, noneText)];
            choices.AddRange(companies.Select(company => KeyValuePair.Create(company.CompanyId, Describe(company.CompanyId, company.CompanyName))));
            if (!choices.Exists(choice => IsSameId(choice.Key, headCompanyId)))
                choices.Add(KeyValuePair.Create(headCompanyId, headCompanyId));
            return choices;
        }

        /// <summary>Returns the choice that stands for an id, spelled as the choice spells it.</summary>
        /// <param name="choices">The choices.</param>
        /// <param name="id">The id.</param>
        /// <returns>The choice's id, or <c>null</c> when none stands for it.</returns>
        public static string? FindChoice(IReadOnlyList<KeyValuePair<string, string>> choices, string id)
            => choices.Where(choice => IsSameId(choice.Key, id)).Select(choice => choice.Key).FirstOrDefault();
    }
}
