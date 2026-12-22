using System.ComponentModel;
using Polhem.Business.Security;

namespace Polhem.Business.UnitTests.Security
{
    /// <summary>
    /// Tests for <see cref="ServiceSessionAllowList"/>.
    /// </summary>
    public class ServiceSessionAllowListTests
    {
        private static readonly ServiceSessionAllowList s_list = new([new ServiceSessionAccount("C001", "batch")]);

        [Theory]
        [InlineData("c001", "batch", true)]
        [InlineData("C001", "batch", true)]
        [InlineData("c001", "Batch", false)]
        [InlineData("c001", "batch ", false)]
        [InlineData("c001", "admin", false)]
        [InlineData("c002", "batch", false)]
        [DisplayName("Contains ignores the case of the company id and compares the user id exactly")]
        public void Contains_ReturnsWhetherListed(string companyId, string userId, bool expected)
            => Assert.Equal(expected, s_list.Contains(companyId, userId));

        [Fact]
        [DisplayName("An empty list contains no account")]
        public void Contains_EmptyList_ReturnsFalse()
            => Assert.False(new ServiceSessionAllowList([]).Contains("c001", "batch"));

        [Theory]
        [InlineData("", "batch")]
        [InlineData("*", "batch")]
        [InlineData("c001", "")]
        [InlineData("c001", " ")]
        [InlineData("c001", " batch")]
        [DisplayName("An entry without a valid company id or with a blank or padded user id is refused")]
        public void Constructor_InvalidEntry_Throws(string companyId, string userId)
            => Assert.Throws<ArgumentException>(() => new ServiceSessionAllowList([new ServiceSessionAccount(companyId, userId)]));
    }
}
