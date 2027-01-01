using Polhem.Api.Core.Messages.System;
using Polhem.Core.Security;
using Polhem.Definition;
using Polhem.JsonRpc.Payload;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// Deployment operator calls of <see cref="SystemApiConnector"/>: signing in with an operator account and changing
    /// its password. Split out for file size only; behaviour is unchanged.
    /// </summary>
    public partial class SystemApiConnector
    {
        /// <summary>
        /// Asynchronously signs in with a deployment operator account. The session belongs to no company.
        /// </summary>
        /// <remarks>
        /// Operator accounts are the deployment's own (ADR-071 decision 10): <see cref="LoginAsync"/> never accepts
        /// one, and this call never accepts a company account. The session holds the deployment privileges and none of
        /// a company's: form and other company calls are refused. The key exchange and the sign-in of
        /// <see cref="PolhemApiClient.Session"/> are those of <see cref="LoginAsync"/>.
        /// </remarks>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="password">The operator's password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<OperatorLoginResponse> OperatorLoginAsync(string operatorId, string password,
            CancellationToken cancellationToken = default)
        {
            var (publicKey, privateKey) = CreateKeyExchange();
            var request = new OperatorLoginRequest()
            {
                OperatorId = operatorId,
                Password = password,
                ClientPublicKey = publicKey
            };
            var result = await ExecuteAsync<OperatorLoginResponse>(SystemActions.OperatorLogin, request, PayloadFormat.Encoded,
                cancellationToken).ConfigureAwait(false);
            SignInOperator(result.AccessToken, result.ApiEncryptionKey, privateKey, result.TimeZone);
            return result;
        }

        /// <summary>
        /// Creates the key pair a sign-in sends the public half of; both are empty in a browser, which has no RSA.
        /// </summary>
        private static (string PublicKey, string PrivateKey) CreateKeyExchange()
        {
            if (OperatingSystem.IsBrowser()) { return (string.Empty, string.Empty); }
            RsaCryptor.GenerateRsaKeyPair(out string publicKey, out string privateKey);
            return (publicKey, privateKey);
        }

        private void SignInOperator(Guid accessToken, string? encryptedKey, string privateKey, string? timeZone)
        {
            byte[] sessionKey = privateKey.Length > 0 && !string.IsNullOrEmpty(encryptedKey)
                ? Convert.FromBase64String(RsaCryptor.DecryptWithPrivateKey(encryptedKey, privateKey))
                : [];
            Client.Session.SignIn(new ApiSessionCredentials(accessToken, sessionKey, timeZone ?? string.Empty));
        }

        /// <summary>
        /// Asynchronously changes the password of the signed-in deployment operator.
        /// </summary>
        /// <param name="currentPassword">The operator's current password.</param>
        /// <param name="newPassword">The new password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only an operator session may call it. A wrong current password, or a new one of an unacceptable length, is
        /// refused with a message for the user. A changed password ends every other session of the operator; this one
        /// stays signed in.
        /// <para>
        /// The call needs an encrypted payload, which a client running in the browser (WebAssembly) cannot send, so the
        /// server refuses it there.
        /// </para>
        /// </remarks>
        public virtual async Task<ChangeOperatorPasswordResponse> ChangeOperatorPasswordAsync(string currentPassword,
            string newPassword, CancellationToken cancellationToken = default)
        {
            var request = new ChangeOperatorPasswordRequest()
            {
                CurrentPassword = currentPassword,
                NewPassword = newPassword
            };
            return await ExecuteAsync<ChangeOperatorPasswordResponse>(SystemActions.ChangeOperatorPassword, request,
                PayloadFormat.Encrypted, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously creates a deployment operator account.
        /// </summary>
        /// <param name="operatorId">The new operator's login id, unique in the deployment.</param>
        /// <param name="operatorName">The operator's display name; empty uses the login id.</param>
        /// <param name="password">The initial password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Restricted to local calls: it works only through an in-process connector on the host
        /// (<see cref="PolhemApiClient.CreateLocal(System.IServiceProvider)"/>), and a remote server refuses it.
        /// The connector must be signed in as an operator. The first account is created on the host, with
        /// <c>db operator add</c>.
        /// </remarks>
        public virtual async Task<AddOperatorResponse> AddOperatorAsync(string operatorId, string operatorName,
            string password, CancellationToken cancellationToken = default)
        {
            var request = new AddOperatorRequest()
            {
                OperatorId = operatorId,
                OperatorName = operatorName,
                Password = password
            };
            return await ExecuteAsync<AddOperatorResponse>(SystemActions.AddOperator, request, PayloadFormat.Plain,
                cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously disables a deployment operator account and ends its sessions.
        /// </summary>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>Restricted to local calls, like <see cref="AddOperatorAsync"/>.</remarks>
        public virtual async Task<DisableOperatorResponse> DisableOperatorAsync(string operatorId,
            CancellationToken cancellationToken = default)
        {
            var request = new DisableOperatorRequest() { OperatorId = operatorId };
            return await ExecuteAsync<DisableOperatorResponse>(SystemActions.DisableOperator, request, PayloadFormat.Plain,
                cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously sets a new password on a deployment operator account and enables it.
        /// </summary>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="password">The new password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>Restricted to local calls, like <see cref="AddOperatorAsync"/>.</remarks>
        public virtual async Task<ResetOperatorPasswordResponse> ResetOperatorPasswordAsync(string operatorId,
            string password, CancellationToken cancellationToken = default)
        {
            var request = new ResetOperatorPasswordRequest()
            {
                OperatorId = operatorId,
                Password = password
            };
            return await ExecuteAsync<ResetOperatorPasswordResponse>(SystemActions.ResetOperatorPassword, request,
                PayloadFormat.Plain, cancellationToken).ConfigureAwait(false);
        }
    }
}
