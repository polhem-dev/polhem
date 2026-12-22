using Polhem.Definition.Identity;

namespace Polhem.Business.Security
{
    /// <summary>
    /// Default <see cref="IDeploymentAuthorizationService"/>. Grants every deployment action to a deployment operator's
    /// session whose account is still enabled with the password it signed in with, and none to any other session.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: accounts belong to a company, and a company account says nothing about the installation, so no
    /// company session holds a deployment privilege. Only an operator session (<see cref="SessionInfo.IsOperator"/>,
    /// signed in through <c>OperatorLogin</c> with an <c>st_operator</c> account) does, under ADR-071 decision 10.
    /// <para>
    /// Both checks read caches: the session flag is set when the session is created, and the account comes from
    /// <see cref="IOperatorInfoService"/>, which drops it on every node when it is disabled or its password changes. The account check repeats
    /// the one the access token validator makes, for a host that replaces the validator. Host code
    /// that creates the system business object itself, without an access token, is not asked: that is how the
    /// <c>db operator</c> commands create the first operator. A call through the API always is.
    /// </para>
    /// </remarks>
    public sealed class DeploymentAuthorizationService : IDeploymentAuthorizationService
    {
        private readonly ISessionInfoService _sessionInfoService;
        private readonly IOperatorInfoService _operatorInfoService;

        /// <summary>
        /// Initializes a new instance of the <see cref="DeploymentAuthorizationService"/> class.
        /// </summary>
        /// <param name="sessionInfoService">The session lookup.</param>
        /// <param name="operatorInfoService">The enabled operator accounts.</param>
        public DeploymentAuthorizationService(ISessionInfoService sessionInfoService, IOperatorInfoService operatorInfoService)
        {
            _sessionInfoService = sessionInfoService ?? throw new ArgumentNullException(nameof(sessionInfoService));
            _operatorInfoService = operatorInfoService ?? throw new ArgumentNullException(nameof(operatorInfoService));
        }

        /// <inheritdoc/>
        public bool Can(Guid accessToken, DeploymentAction action)
        {
            if (action == DeploymentAction.None || accessToken == Guid.Empty) { return false; }
            var session = _sessionInfoService.Get(accessToken);
            if (session is not { IsOperator: true } || session.ExpiredAt < DateTime.UtcNow) { return false; }
            return OperatorSessionCheck.TryGetCurrent(session, _sessionInfoService, _operatorInfoService, out _);
        }
    }
}
