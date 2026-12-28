using Polhem.Definition.Identity;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// An <see cref="ICompanyInfoService"/> over a fixed list of enabled companies of one group.
    /// </summary>
    /// <param name="headDatabaseId">The database of the group's head company.</param>
    /// <param name="companyIds">The companies, the head company first.</param>
    public sealed class TestCompanyInfoService(string headDatabaseId, params string[] companyIds) : ICompanyInfoService
    {
        /// <inheritdoc/>
        public CompanyInfo? Get(string companyId)
            => companyIds.Where(id => string.Equals(id, companyId, StringComparison.OrdinalIgnoreCase))
                .Select(id => new CompanyInfo
                {
                    CompanyId = id,
                    IsInGroup = true,
                    IsHeadCompany = id == companyIds[0],
                    HeadCompanyDatabaseId = headDatabaseId,
                })
                .FirstOrDefault();

        /// <inheritdoc/>
        public void Set(CompanyInfo companyInfo) => throw new NotSupportedException();

        /// <inheritdoc/>
        public void Remove(string companyId) => throw new NotSupportedException();
    }
}
