using MessagePack.Formatters;

namespace Polhem.Api.Core.MessagePack
{
    internal static partial class WireContracts
    {
        /// <summary>
        /// Registers the wire contracts of external sign-in: its system messages and the types they carry.
        /// </summary>
        private static void AddExternalSignInMessages(List<IMessagePackFormatter> list)
        {
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListSignInProvidersRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListSignInProvidersRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListSignInProvidersResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListSignInProvidersResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListSignInProvidersResponse.Providers), static x => x.Providers, static (x, v) => x.Providers = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListSignInProvidersResponse.StartUrl), static x => x.StartUrl, static (x, v) => x.StartUrl = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.OperatorExternalLoginRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginRequest.ProviderId), static x => x.ProviderId, static (x, v) => x.ProviderId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginRequest.Code), static x => x.Code, static (x, v) => x.Code = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginRequest.CodeVerifier), static x => x.CodeVerifier, static (x, v) => x.CodeVerifier = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginRequest.ClientPublicKey), static x => x.ClientPublicKey, static (x, v) => x.ClientPublicKey = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.AccessToken), static x => x.AccessToken, static (x, v) => x.AccessToken = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.ApiEncryptionKey), static x => x.ApiEncryptionKey, static (x, v) => x.ApiEncryptionKey = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.OperatorName), static x => x.OperatorName, static (x, v) => x.OperatorName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.TimeZone), static x => x.TimeZone, static (x, v) => x.TimeZone = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.Culture), static x => x.Culture, static (x, v) => x.Culture = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.LinkTicket), static x => x.LinkTicket, static (x, v) => x.LinkTicket = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorExternalLoginResponse.IdentityName), static x => x.IdentityName, static (x, v) => x.IdentityName = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest.LinkTicket), static x => x.LinkTicket, static (x, v) => x.LinkTicket = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest.CodeVerifier), static x => x.CodeVerifier, static (x, v) => x.CodeVerifier = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest.Password), static x => x.Password, static (x, v) => x.Password = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityRequest.ClientPublicKey), static x => x.ClientPublicKey, static (x, v) => x.ClientPublicKey = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.AccessToken), static x => x.AccessToken, static (x, v) => x.AccessToken = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.ApiEncryptionKey), static x => x.ApiEncryptionKey, static (x, v) => x.ApiEncryptionKey = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.OperatorName), static x => x.OperatorName, static (x, v) => x.OperatorName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.TimeZone), static x => x.TimeZone, static (x, v) => x.TimeZone = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LinkOperatorIdentityResponse.Culture), static x => x.Culture, static (x, v) => x.Culture = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListOperatorIdentitiesRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListOperatorIdentitiesRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListOperatorIdentitiesResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListOperatorIdentitiesResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListOperatorIdentitiesResponse.Identities), static x => x.Identities, static (x, v) => x.Identities = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.UnlinkOperatorIdentityRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentityRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentityRequest.IdentityRowId), static x => x.IdentityRowId, static (x, v) => x.IdentityRowId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentityRequest.CurrentPassword), static x => x.CurrentPassword, static (x, v) => x.CurrentPassword = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.UnlinkOperatorIdentityResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentityResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListIdentityProvidersRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListIdentityProvidersRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListIdentityProvidersResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListIdentityProvidersResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListIdentityProvidersResponse.Providers), static x => x.Providers, static (x, v) => x.Providers = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListIdentityProvidersResponse.CanStoreSecret), static x => x.CanStoreSecret, static (x, v) => x.CanStoreSecret = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListIdentityProvidersResponse.CallbackUrl), static x => x.CallbackUrl, static (x, v) => x.CallbackUrl = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.ProviderId), static x => x.ProviderId, static (x, v) => x.ProviderId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.IsNew), static x => x.IsNew, static (x, v) => x.IsNew = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.ProviderName), static x => x.ProviderName, static (x, v) => x.ProviderName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.Kind), static x => x.Kind, static (x, v) => x.Kind = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.Issuer), static x => x.Issuer, static (x, v) => x.Issuer = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.ClientId), static x => x.ClientId, static (x, v) => x.ClientId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.ClientSecret), static x => x.ClientSecret, static (x, v) => x.ClientSecret = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.ClientAuthentication), static x => x.ClientAuthentication, static (x, v) => x.ClientAuthentication = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.ConfirmIdentityImpact), static x => x.ConfirmIdentityImpact, static (x, v) => x.ConfirmIdentityImpact = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.PreviousIssuer), static x => x.PreviousIssuer, static (x, v) => x.PreviousIssuer = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderRequest.PreviousClientId), static x => x.PreviousClientId, static (x, v) => x.PreviousClientId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SaveIdentityProviderResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderResponse.Saved), static x => x.Saved, static (x, v) => x.Saved = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveIdentityProviderResponse.AffectedIdentityCount), static x => x.AffectedIdentityCount, static (x, v) => x.AffectedIdentityCount = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetIdentityProviderEnabledRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetIdentityProviderEnabledRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetIdentityProviderEnabledRequest.ProviderId), static x => x.ProviderId, static (x, v) => x.ProviderId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetIdentityProviderEnabledRequest.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetIdentityProviderEnabledResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetIdentityProviderEnabledResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.TestIdentityProviderRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.TestIdentityProviderRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.TestIdentityProviderRequest.Kind), static x => x.Kind, static (x, v) => x.Kind = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.TestIdentityProviderRequest.Issuer), static x => x.Issuer, static (x, v) => x.Issuer = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.TestIdentityProviderResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.TestIdentityProviderResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.TestIdentityProviderResponse.Succeeded), static x => x.Succeeded, static (x, v) => x.Succeeded = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.TestIdentityProviderResponse.ErrorMessage), static x => x.ErrorMessage, static (x, v) => x.ErrorMessage = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetOperatorIdentitiesRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetOperatorIdentitiesRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetOperatorIdentitiesRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetOperatorIdentitiesResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetOperatorIdentitiesResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetOperatorIdentitiesResponse.Identities), static x => x.Identities, static (x, v) => x.Identities = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.UnlinkOperatorIdentitiesRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentitiesRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentitiesRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.UnlinkOperatorIdentitiesResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentitiesResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.UnlinkOperatorIdentitiesResponse.UnlinkedCount), static x => x.UnlinkedCount, static (x, v) => x.UnlinkedCount = v)
                .Build());

            list.Add(WireContract.For<Polhem.Definition.Identity.SignInProvider>()
                .Member(nameof(Polhem.Definition.Identity.SignInProvider.ProviderId), static x => x.ProviderId, static (x, v) => x.ProviderId = v)
                .Member(nameof(Polhem.Definition.Identity.SignInProvider.ProviderName), static x => x.ProviderName, static (x, v) => x.ProviderName = v)
                .Build());

            list.Add(WireContract.For<Polhem.Definition.Identity.OperatorIdentitySummary>()
                .Member(nameof(Polhem.Definition.Identity.OperatorIdentitySummary.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Member(nameof(Polhem.Definition.Identity.OperatorIdentitySummary.Issuer), static x => x.Issuer, static (x, v) => x.Issuer = v)
                .Member(nameof(Polhem.Definition.Identity.OperatorIdentitySummary.DisplayName), static x => x.DisplayName, static (x, v) => x.DisplayName = v)
                .Member(nameof(Polhem.Definition.Identity.OperatorIdentitySummary.LinkedAt), static x => x.LinkedAt, static (x, v) => x.LinkedAt = v)
                .Member(nameof(Polhem.Definition.Identity.OperatorIdentitySummary.LastLoginAt), static x => x.LastLoginAt, static (x, v) => x.LastLoginAt = v)
                .Build());

            list.Add(WireContract.For<Polhem.Definition.Identity.IdentityProviderSummary>()
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.ProviderId), static x => x.ProviderId, static (x, v) => x.ProviderId = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.ProviderName), static x => x.ProviderName, static (x, v) => x.ProviderName = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.Kind), static x => x.Kind, static (x, v) => x.Kind = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.Issuer), static x => x.Issuer, static (x, v) => x.Issuer = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.ClientId), static x => x.ClientId, static (x, v) => x.ClientId = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.HasClientSecret), static x => x.HasClientSecret, static (x, v) => x.HasClientSecret = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.ClientAuthentication), static x => x.ClientAuthentication, static (x, v) => x.ClientAuthentication = v)
                .Member(nameof(Polhem.Definition.Identity.IdentityProviderSummary.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Build());
        }
    }
}
