using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Definition.Security;

namespace Polhem.Definition.UnitTests.Security
{
    /// <summary>
    /// Tests of <see cref="ConfigSecretProtector"/>.
    /// </summary>
    public class ConfigSecretProtectorTests
    {
        private readonly ConfigSecretProtector _protector = new(AesCbcHmacKeyGenerator.GenerateCombinedKey());

        [Fact]
        [DisplayName("A protected secret is unreadable text that only the same key turns back")]
        public void Protect_RoundTrips()
        {
            string text = _protector.Protect("secret");

            Assert.StartsWith("enc:", text, StringComparison.Ordinal);
            Assert.DoesNotContain("secret", text, StringComparison.Ordinal);
            Assert.Equal("secret", _protector.Unprotect(text));
            Assert.Empty(new ConfigSecretProtector(AesCbcHmacKeyGenerator.GenerateCombinedKey()).Unprotect(text));
        }

        [Theory]
        [InlineData("secret")]
        [InlineData("enc:")]
        [InlineData("enc:not base64")]
        [InlineData("enc:AAAA")]
        [InlineData("")]
        [DisplayName("A text that Protect did not write is empty, a plain one included")]
        public void Unprotect_ForeignText_IsEmpty(string text) => Assert.Empty(_protector.Unprotect(text));

        [Fact]
        [DisplayName("Without a key nothing is protected and nothing is read")]
        public void NoKey_IsUnavailable()
        {
            var protector = new ConfigSecretProtector(null);

            Assert.False(protector.IsAvailable);
            Assert.Throws<InvalidOperationException>(() => protector.Protect("secret"));
            Assert.Empty(protector.Unprotect(_protector.Protect("secret")));
        }
    }
}
