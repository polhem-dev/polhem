using Polhem.Definition.Database;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    /// <summary>
    /// Runs every <see cref="GroupAccessTests"/> case with the first other company in a database of its own, on another provider
    /// than the head company's, while the second one stays with the head company.
    /// </summary>
    public sealed class GroupAccessAcrossDatabasesTests(PermittedSharedDbFixture fx) : GroupAccessTests(fx)
    {
        /// <inheritdoc/>
        protected override string DatabaseOfA => TestDbConventions.GetDatabaseId(DatabaseType.SQLite, DbCategoryIds.Company);
    }
}
