using Polhem.Definition.Identity;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// An <see cref="ICompanyInfoService"/> over a fixed list of enabled companies and their databases.
    /// </summary>
    /// <param name="companies">The company ids and the id of the database each uses.</param>
    public sealed class TestCompanyInfoService(params (string CompanyId, string DatabaseId)[] companies) : ICompanyInfoService
    {
        /// <inheritdoc/>
        public CompanyInfo? Get(string companyId)
            => companies.Where(item => string.Equals(item.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
                .Select(item => new CompanyInfo { CompanyId = item.CompanyId, CompanyDatabaseId = item.DatabaseId })
                .FirstOrDefault();

        /// <inheritdoc/>
        public void Set(CompanyInfo companyInfo) => throw new NotSupportedException();

        /// <inheritdoc/>
        public void Remove(string companyId) => throw new NotSupportedException();
    }
}
