using Polhem.Definition.Identity;
using Polhem.Definition.Storage;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Reads the <see cref="DeploymentTenancy"/> a host runs with from its system settings.
    /// </summary>
    internal static class DeploymentTenancyReader
    {
        /// <summary>
        /// Reads the settings; a host without a system settings definition serves one organization.
        /// </summary>
        /// <param name="defineAccess">Reads the system settings.</param>
        internal static DeploymentTenancy Read(IDefineAccess defineAccess)
        {
            try
            {
                return new DeploymentTenancy(defineAccess.GetSystemSettings().CommonConfiguration.IsMultiTenant);
            }
            catch (FileNotFoundException)
            {
                // A host that hands its settings to `AddPolhemFramework` in code has no file that could say otherwise.
                return new DeploymentTenancy(false);
            }
        }
    }
}
