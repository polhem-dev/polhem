using Polhem.Definition.Database;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Marks a parameterized test that needs a SQL Server query to wait for a lock. It is skipped where <see cref="DbTheoryAttribute"/>
    /// skips it, and, outside CI, when a test database has <c>READ_COMMITTED_SNAPSHOT</c> on.
    /// </summary>
    public sealed class ReadLockTheoryAttribute : DbTheoryAttribute
    {
        /// <summary>
        /// Initializes a new instance of <see cref="ReadLockTheoryAttribute"/>.
        /// </summary>
        public ReadLockTheoryAttribute() : base(DatabaseType.SQLServer)
        {
            Skip ??= ReadLockTests.SkipReason;
        }
    }
}
