using Polhem.Business.Security;
using Polhem.Definition.Security;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;

namespace Polhem.Business.Validator
{
    /// <summary>
    /// Default implementation of <see cref="IAccessTokenValidator"/>.
    /// Validates the access token against the session info store.
    /// </summary>
    public sealed class AccessTokenValidator : IAccessTokenValidator
    {
        private readonly ISessionInfoService _sessionInfoService;
        private readonly IOperatorInfoService _operatorInfoService;

        /// <summary>
        /// Initializes a new instance of the <see cref="AccessTokenValidator"/> class.
        /// </summary>
        /// <param name="sessionInfoService">The session lookup.</param>
        /// <param name="operatorInfoService">
        /// The enabled operator accounts, which a deployment operator's session must still have.
        /// </param>
        public AccessTokenValidator(ISessionInfoService sessionInfoService, IOperatorInfoService operatorInfoService)
        {
            _sessionInfoService = sessionInfoService ?? throw new ArgumentNullException(nameof(sessionInfoService));
            _operatorInfoService = operatorInfoService ?? throw new ArgumentNullException(nameof(operatorInfoService));
        }

        /// <summary>
        /// Validates whether the specified access token is valid.
        /// </summary>
        /// <param name="accessToken">The access token to validate.</param>
        /// <returns>True if the access token is valid; otherwise, false.</returns>
        public bool Validate(Guid accessToken)
        {
            // If AccessToken is Guid.Empty, throw an unauthorized exception
            if (ValueUtilities.IsEmpty(accessToken))
            {
                throw new AuthenticationRequiredException(PolhemMessages.SessionAccessTokenRequired, "Access token is required.");
            }

            var sessionInfo = _sessionInfoService.Get(accessToken);
            if (sessionInfo == null)
                throw new AuthenticationRequiredException(PolhemMessages.SessionNotFound, "Session key not found or expired.");

            if (sessionInfo.ExpiredAt < DateTime.UtcNow)
                throw new AuthenticationRequiredException(PolhemMessages.SessionExpired, "Session has expired.");

            // IMPORTANT: an operator session lives only while its account is enabled and keeps the password it signed in
            // with. The cached account is dropped on every node when either changes (cache-notify), so the session ends
            // with it instead of at its expiry (ADR-071 decision 10). The session is removed as well. The one session the
            // password was changed through goes on.
            if (sessionInfo.IsOperator
                && !OperatorSessionCheck.TryGetCurrent(sessionInfo, _sessionInfoService, _operatorInfoService, out sessionInfo))
            {
                throw new AuthenticationRequiredException(PolhemMessages.SessionNotFound, "Session key not found or expired.");
            }

            return sessionInfo.AccessToken == accessToken;
        }
    }
}
