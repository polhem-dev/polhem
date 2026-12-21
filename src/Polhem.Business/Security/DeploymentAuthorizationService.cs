using Polhem.Definition.Identity;

namespace Polhem.Business.Security
{
    /// <summary>
    /// Default <see cref="IDeploymentAuthorizationService"/>. Denies every deployment action to every session for now.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: accounts belong to a company, and a company account says nothing about the installation, so no
    /// customer session may hold a deployment privilege. The operator accounts that will (<c>st_operator</c>) do not
    /// sign in yet, so until they do every remote deployment action is refused. In-process calls on the host still
    /// manage API keys, as their own local-call bypass allows.
    /// </remarks>
    public sealed class DeploymentAuthorizationService : IDeploymentAuthorizationService
    {
        /// <inheritdoc/>
        public bool Can(Guid accessToken, DeploymentAction action)
        {
            // TODO: answer for an operator session once operators sign in (https://github.com/polhem-dev/polhem/issues/772).
            return false;
        }
    }
}
