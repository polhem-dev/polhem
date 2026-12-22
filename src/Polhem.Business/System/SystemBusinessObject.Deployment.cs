using Polhem.Business.Security;
using Polhem.Core.Exceptions;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;

namespace Polhem.Business.System
{
    /// <summary>
    /// The operator check that the deployment-level methods of <see cref="SystemBusinessObject"/> share.
    /// </summary>
    public partial class SystemBusinessObject
    {
        /// <summary>
        /// Rejects a call whose access token is not that of a signed-in operator with the authorization.
        /// </summary>
        /// <param name="action">The deployment-level action attempted.</param>
        /// <remarks>
        /// <para>
        /// WARNING: this is for an in-process call only; the caller refuses a remote one first. A business object without an
        /// access token passes, and that is deliberate: it was created by the host's own code or by a command run on the
        /// host, which the first operator account and the deployment's definitions depend on. A client's call never gets
        /// here without a token, because the methods that use this check are declared
        /// <see cref="Polhem.Definition.Security.ApiAccessRequirement.Authenticated"/>.
        /// </para>
        /// <para>
        /// A call that carries a token comes from a front end hosting the backend in its own process. Its user must be an
        /// operator, whatever a replaced <see cref="IDeploymentAuthorizationService"/> grants a company session: the
        /// action reaches every company of the deployment.
        /// </para>
        /// </remarks>
        /// <exception cref="AuthenticationRequiredException">The token's session has ended.</exception>
        /// <exception cref="UserMessageException">
        /// The session is not an operator's, or the deployment authorization denies the operator.
        /// </exception>
        private void RequireOperatorOrHost(DeploymentAction action)
        {
            if (AccessToken == Guid.Empty) { return; }

            var session = RequireCurrentSession();
            if (session is not { IsOperator: true }
                || !Services.GetRequiredService<IDeploymentAuthorizationService>().Can(AccessToken, action))
            {
                throw new UserMessageException(PolhemMessages.OperatorSessionRequired,
                    "This operation is only available to a signed-in operator.");
            }
        }

        /// <summary>
        /// Gets the session of the call, which must be live and, for an operator, still belong to its account.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: the account is checked here and not left to the authorization service, which a host may replace with
        /// one that knows nothing of it. The access token validator does not cover it either: it does not run for a method
        /// that allows anonymous calls, nor for a business object called without the dispatcher.
        /// </remarks>
        /// <exception cref="AuthenticationRequiredException">The session has ended.</exception>
        private SessionInfo RequireCurrentSession()
        {
            RequireLiveSession();
            var session = SessionInfoService.Get(AccessToken);
            if (session is null || (session.IsOperator && !OperatorSessionCheck.TryGetCurrent(session, SessionInfoService,
                    Services.GetRequiredService<IOperatorInfoService>(), out session)))
            {
                throw new AuthenticationRequiredException(PolhemMessages.SessionNotFound, "Session key not found or expired.");
            }
            return session;
        }
    }
}
