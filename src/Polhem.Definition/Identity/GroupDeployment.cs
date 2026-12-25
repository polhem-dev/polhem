using Polhem.Definition.Settings;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// The company group a server was started with: whether there is one, its head company and how its companies are laid
    /// out over the databases.
    /// </summary>
    /// <remarks>
    /// Read from the system settings once and immutable, so every decision of a running server follows the settings its
    /// startup check accepted. Server code uses this and not <see cref="Polhem.Core.SysInfo.IsGroupDeployment"/>, which a
    /// process that is also the client of another server takes over from that server.
    /// </remarks>
    public sealed class GroupDeployment
    {
        /// <summary>
        /// Initializes a new <see cref="GroupDeployment"/> from the system settings.
        /// </summary>
        /// <param name="settings">The system settings.</param>
        public GroupDeployment(SystemSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            IsGroup = settings.CommonConfiguration.IsGroupDeployment;
            if (!IsGroup) { return; }
            HeadCompanyId = CompanyInfo.NormalizeId((settings.BackendConfiguration.HeadCompanyId ?? string.Empty).Trim());
            DatabaseMode = settings.BackendConfiguration.GroupDatabaseMode;
        }

        /// <summary>
        /// Gets whether the deployment is a company group.
        /// </summary>
        public bool IsGroup { get; }

        /// <summary>
        /// Gets the head company's id in its stored form; empty when the deployment is not a group.
        /// </summary>
        public string HeadCompanyId { get; } = string.Empty;

        /// <summary>
        /// Gets the database layout; <see cref="GroupDatabaseMode.None"/> when the deployment is not a group.
        /// </summary>
        public GroupDatabaseMode DatabaseMode { get; }

        /// <summary>
        /// Gets whether a company is the group's head company; <c>false</c> for every company when there is no group.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        public bool IsHeadCompany(string? companyId)
            => IsGroup && HeadCompanyId.Length > 0
               && string.Equals(HeadCompanyId, companyId, StringComparison.OrdinalIgnoreCase);
    }
}
