using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Core.UnitTests.Operators
{
    /// <summary>
    /// Tests of <see cref="OperatorExternalSignInRules"/> and <see cref="OperatorIdentityProviderRules"/>.
    /// </summary>
    public class OperatorExternalSignInRulesTests
    {
        private const string Directory = "7f3c0000-0000-0000-0000-000000000001";

        [Fact]
        [DisplayName("The start address carries the hash of the verifier, never the verifier, and escapes what it is given")]
        public void BuildStartAddress_HashesVerifier()
        {
            string verifier = OperatorExternalSignInRules.CreateVerifier();

            string address = OperatorExternalSignInRules.BuildStartAddress("https://erp.example.com/start", "entra", "https://erp.example.com/a?b=c", verifier);

            string challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            Assert.Equal($"https://erp.example.com/start?provider=entra&return_url=https%3A%2F%2Ferp.example.com%2Fa%3Fb%3Dc&code_challenge={challenge}", address);
            Assert.Equal(43, verifier.Length);
            Assert.NotEqual(verifier, OperatorExternalSignInRules.CreateVerifier());
        }

        [Theory]
        [InlineData("https://x/operator/sign-in", false, null)]
        [InlineData("https://x/operator/sign-in?culture=en", false, null)]
        [InlineData("https://x/operator/sign-in?code=", false, null)]
        [InlineData("https://x/operator/sign-in#?code=a", false, null)]
        [InlineData("https://x/operator/sign-in?code=a%2Bb#top", true, "a+b")]
        [InlineData("https://x/operator/sign-in?error=access_denied", true, null)]
        [InlineData("https://x/operator/sign-in?code=a&error=access_denied", true, null)]
        [DisplayName("An address is that of a returning sign-in when it has a code or an error, and an error wins")]
        public void TryReadReturn_ReadsCodeOrError(string address, bool returned, string? expected)
        {
            Assert.Equal(returned, OperatorExternalSignInRules.TryReadReturn(address, out string? code));
            Assert.Equal(expected, code);
        }

        [Theory]
        [InlineData(IdentityProviderKind.MicrosoftEntra, " " + Directory + " ", null, "https://login.microsoftonline.com/" + Directory + "/v2.0")]
        [InlineData(IdentityProviderKind.MicrosoftEntra, Directory, "https://login.microsoftonline.us/other/v2.0", "https://login.microsoftonline.com/" + Directory + "/v2.0")]
        [InlineData(IdentityProviderKind.MicrosoftEntra, Directory, "https://login.microsoftonline.us/7f3c0000-0000-0000-0000-000000000009/v2.0", "https://login.microsoftonline.us/" + Directory + "/v2.0")]
        [InlineData(IdentityProviderKind.MicrosoftEntra, "https://login.microsoftonline.us/x/v2.0", null, "https://login.microsoftonline.us/x/v2.0")]
        [InlineData(IdentityProviderKind.MicrosoftEntra, " ", null, "")]
        [InlineData(IdentityProviderKind.Google, null, null, IdentityProviderInfo.GoogleIssuer)]
        [InlineData(IdentityProviderKind.OpenIdConnect, " https://login.example.com ", null, "https://login.example.com")]
        [DisplayName("The provider address follows the kind, and a provider on a national cloud keeps its host")]
        public void BuildIssuer_FollowsKind(IdentityProviderKind kind, string? input, string? stored, string expected)
            => Assert.Equal(expected, OperatorIdentityProviderRules.BuildIssuer(kind, input, stored));

        [Fact]
        [DisplayName("The directory id is read from the address of a Microsoft Entra provider")]
        public void ReadDirectoryId_ReturnsTenant()
        {
            Assert.Equal(Directory, OperatorIdentityProviderRules.ReadDirectoryId($"https://login.microsoftonline.com/{Directory}/v2.0"));
            Assert.Equal("https://login.example.com", OperatorIdentityProviderRules.ReadDirectoryId("https://login.example.com"));
        }
    }
}
