using System.ComponentModel;
using Polhem.Business.Security;
using Polhem.Definition.Identity;

namespace Polhem.Business.UnitTests.Security
{
    /// <summary>
    /// Checks <see cref="DeploymentAuthorizationService"/> while no account can be a deployment administrator: a
    /// company account may never change the deployment, whatever its session.
    /// </summary>
    public class DeploymentAuthorizationServiceTests
    {
        [Theory]
        [InlineData(true, DeploymentAction.ManageApiKey)]
        [InlineData(false, DeploymentAction.ManageApiKey)]
        [InlineData(false, DeploymentAction.None)]
        [DisplayName("No session is authorized to change the deployment")]
        public void Can_AnySession_ReturnsFalse(bool emptyToken, DeploymentAction action)
        {
            var service = new DeploymentAuthorizationService();

            Assert.False(service.Can(emptyToken ? Guid.Empty : Guid.NewGuid(), action));
        }
    }
}
