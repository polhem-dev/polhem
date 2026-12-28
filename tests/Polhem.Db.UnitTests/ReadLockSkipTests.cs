using System.ComponentModel;
using Polhem.Tests.Shared;

namespace Polhem.Db.UnitTests
{
    public class ReadLockSkipTests
    {
        [Fact]
        [DisplayName("The read lock tests are skipped when a test database keeps row versions, and the reason names it")]
        public void GetSkipReason_RowVersionDatabase_NamesIt()
            => Assert.Contains("company", ReadLockTests.GetSkipReason(false, "x", _ => ["company"]), StringComparison.Ordinal);

        [Fact]
        [DisplayName("The read lock tests run when no test database keeps row versions")]
        public void GetSkipReason_NoRowVersionDatabase_ReturnsNull()
            => Assert.Null(ReadLockTests.GetSkipReason(false, "x", _ => []));

        [Fact]
        [DisplayName("The read lock tests are never skipped in CI, whatever its databases are set to")]
        public void GetSkipReason_InCi_ReturnsNull()
            => Assert.Null(ReadLockTests.GetSkipReason(true, "x", _ => ["common"]));
    }
}
