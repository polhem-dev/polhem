using System.ComponentModel;
using Polhem.Definition.Identity;

namespace Polhem.Definition.UnitTests.Identity
{
    /// <summary>
    /// Tests of the rules for a provider id and address in <see cref="IdentityProviderInfo"/>.
    /// </summary>
    public class IdentityProviderInfoTests
    {
        private const string Tenant = "https://login.microsoftonline.com/0f0f0f0f-1111-2222-3333-444444444444/v2.0";

        [Theory]
        [InlineData("corp", true)]
        [InlineData("corp-2", true)]
        [InlineData("Corp", false)]
        [InlineData("corp_2", false)]
        [InlineData("corp\n", false)]
        [InlineData("a2345678901234567890x", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        [DisplayName("IsValidId accepts 1 to 20 lowercase letters, digits and hyphens only")]
        public void IsValidId_ChecksSpelling(string? id, bool expected) => Assert.Equal(expected, IdentityProviderInfo.IsValidId(id));

        [Theory]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://login.example.com", true)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://login.example.com/realms/erp", true)]
        [InlineData(IdentityProviderKind.OpenIdConnect, Tenant, true)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://login.microsoftonline.com/common/v2.0", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://login.microsoftonline.us/organizations/v2.0", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "http://login.example.com", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://user@login.example.com", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://login.example.com?a=b", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "https://login.example.com#a", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "login.example.com", false)]
        [InlineData(IdentityProviderKind.OpenIdConnect, "", false)]
        [InlineData(IdentityProviderKind.Google, "https://accounts.google.com", true)]
        [InlineData(IdentityProviderKind.Google, "https://accounts.google.com.example.com", false)]
        [InlineData(IdentityProviderKind.MicrosoftEntra, Tenant, true)]
        [InlineData(IdentityProviderKind.MicrosoftEntra, "https://login.microsoftonline.com/common/v2.0", false)]
        [InlineData(IdentityProviderKind.MicrosoftEntra, "https://login.microsoftonline.com/organizations/v2.0", false)]
        [InlineData(IdentityProviderKind.MicrosoftEntra, "https://login.microsoftonline.com/consumers/v2.0", false)]
        [InlineData(IdentityProviderKind.MicrosoftEntra, "https://login.microsoftonline.com/9188040d-6c67-4c5b-b112-36a304b66dad/v2.0", false)]
        [InlineData(IdentityProviderKind.MicrosoftEntra, "https://login.microsoftonline.com/0f0f0f0f-1111-2222-3333-444444444444", false)]
        [InlineData((IdentityProviderKind)9, "https://login.example.com", false)]
        [DisplayName("IsValidIssuer accepts an https address of the kind, and for Entra only the one of a single organization")]
        public void IsValidIssuer_ChecksKind(IdentityProviderKind kind, string issuer, bool expected)
            => Assert.Equal(expected, IdentityProviderInfo.IsValidIssuer(kind, issuer));

        [Theory]
        [InlineData(" https://a.example.com/ ", "https://a.example.com")]
        [InlineData("https://a.example.com//", "https://a.example.com/")]
        [InlineData(null, "")]
        [DisplayName("NormalizeIssuer removes the spaces and one slash at the end")]
        public void NormalizeIssuer_RemovesOneSlash(string? issuer, string expected)
            => Assert.Equal(expected, IdentityProviderInfo.NormalizeIssuer(issuer));
    }
}
