using System.ComponentModel;
using Polhem.Api.Core.MessagePack;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.UnitTests.System
{
    /// <summary>
    /// Wire-level round-trip serialization tests of the external sign-in messages, with items in their lists, through
    /// <see cref="MessagePackCodec"/>.
    /// </summary>
    public class ExternalSignInMessagePackTests
    {
        private static void AssertRoundTrips<T>(T message) where T : class
            => Assert.Equivalent(message, MessagePackCodec.Deserialize<T>(MessagePackCodec.Serialize(message)), strict: true);

        [Fact]
        [DisplayName("The sign-in messages round-trip every member")]
        public void SignInMessages_RoundTrip()
        {
            AssertRoundTrips(new ListSignInProvidersResponse
            {
                StartUrl = "https://erp.example.com/start",
                Providers = [new SignInProvider { ProviderId = "corp", ProviderName = "Corp" }],
            });
            AssertRoundTrips(new OperatorExternalLoginRequest { ProviderId = "corp", Code = "c", CodeVerifier = "v", ClientPublicKey = "k" });
            AssertRoundTrips(new OperatorExternalLoginResponse
            {
                AccessToken = Guid.NewGuid(), ExpiredAt = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc), ApiEncryptionKey = "e",
                OperatorId = "ops1", OperatorName = "Ops", TimeZone = "Asia/Taipei", Culture = "zh-TW", LinkTicket = "t", IdentityName = "Pat",
            });
            AssertRoundTrips(new LinkOperatorIdentityRequest { LinkTicket = "t", CodeVerifier = "v", OperatorId = "ops1", Password = "p", ClientPublicKey = "k" });
        }

        [Fact]
        [DisplayName("The identity lists and the provider messages round-trip every member")]
        public void ManagementMessages_RoundTrip()
        {
            OperatorIdentitySummary CreateIdentity() => new()
            {
                RowId = Guid.NewGuid(), Issuer = "https://login.example.com", DisplayName = "Pat",
                LinkedAt = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc), LastLoginAt = new DateTime(2027, 1, 3, 3, 4, 5, DateTimeKind.Utc),
            };
            AssertRoundTrips(new ListOperatorIdentitiesResponse { Identities = [CreateIdentity(), CreateIdentity()] });
            AssertRoundTrips(new GetOperatorIdentitiesResponse { Identities = [CreateIdentity()] });
            AssertRoundTrips(new ListIdentityProvidersResponse
            {
                CanStoreSecret = true,
                CallbackUrl = "https://erp.example.com/auth/external/callback",
                Providers =
                [
                    new IdentityProviderSummary
                    {
                        ProviderId = "corp", ProviderName = "Corp", Kind = IdentityProviderKind.Google, Issuer = "https://accounts.google.com",
                        ClientId = "client", HasClientSecret = true, ClientAuthentication = IdentityProviderClientAuthentication.Basic, Enabled = true,
                    },
                ],
            });
            AssertRoundTrips(new SaveIdentityProviderRequest
            {
                ProviderId = "corp", IsNew = true, ProviderName = "Corp", Kind = IdentityProviderKind.MicrosoftEntra, Issuer = "https://login.example.com",
                ClientId = "client", ClientSecret = "s", ClientAuthentication = IdentityProviderClientAuthentication.Post, Enabled = true,
                ConfirmIdentityImpact = true, PreviousIssuer = "https://old.example.com", PreviousClientId = "old-client",
            });
        }
    }
}
