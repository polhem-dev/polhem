using Polhem.Definition.Identity;

namespace Polhem.Business.UnitTests.Security
{
    /// <summary>
    /// A replaced deployment authorization that answers every question the same, whatever the session, and records it.
    /// </summary>
    internal sealed class FixedDeploymentAuthorization(bool allowed) : IDeploymentAuthorizationService
    {
        public List<DeploymentAction> Asked { get; } = [];

        public bool Can(Guid accessToken, DeploymentAction action)
        {
            Asked.Add(action);
            return allowed;
        }
    }
}
