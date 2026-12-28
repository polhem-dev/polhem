namespace Polhem.Definition.Identity
{
    /// <summary>
    /// Whether the running host serves one organization or several tenants, as its settings said when it started
    /// (<see cref="Settings.CommonConfiguration.IsMultiTenant"/>).
    /// </summary>
    /// <remarks>
    /// Registered as a singleton by the host. The settings file can be edited while the host runs, and takes effect at the next
    /// start. It decides how tenants are managed and never who may enter a company: that follows from the tenants alone.
    /// </remarks>
    public sealed class DeploymentTenancy
    {
        /// <summary>
        /// Initializes a new <see cref="DeploymentTenancy"/>.
        /// </summary>
        /// <param name="isMultiTenant">Whether the deployment serves several tenants.</param>
        public DeploymentTenancy(bool isMultiTenant)
        {
            IsMultiTenant = isMultiTenant;
        }

        /// <summary>Gets whether the deployment serves several tenants.</summary>
        public bool IsMultiTenant { get; }
    }
}
