using Polhem.Definition.Database;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Marks a test that needs a SQL Server query to wait for a lock. It is skipped where <see cref="DbFactAttribute"/>
    /// skips it, and, outside CI, when a test database has <c>READ_COMMITTED_SNAPSHOT</c> on.
    /// </summary>
    public sealed class ReadLockFactAttribute : DbFactAttribute
    {
        /// <summary>
        /// Initializes a new instance of <see cref="ReadLockFactAttribute"/>.
        /// </summary>
        public ReadLockFactAttribute() : base(DatabaseType.SQLServer)
        {
            Skip ??= ReadLockTests.SkipReason;
        }
    }
}
