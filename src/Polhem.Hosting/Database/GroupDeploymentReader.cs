using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Reads the <see cref="GroupDeployment"/> a host runs from its system settings.
    /// </summary>
    internal static class GroupDeploymentReader
    {
        /// <summary>
        /// Reads the group from the system settings; there is no group when the host has no system settings definition.
        /// </summary>
        /// <param name="defineAccess">Reads the system settings.</param>
        internal static GroupDeployment Read(IDefineAccess defineAccess)
        {
            try
            {
                return new GroupDeployment(defineAccess.GetSystemSettings());
            }
            catch (FileNotFoundException)
            {
                // A host that hands its settings to `AddPolhemFramework` in code has no file that could declare a group.
                return new GroupDeployment(new SystemSettings());
            }
        }
    }
}
