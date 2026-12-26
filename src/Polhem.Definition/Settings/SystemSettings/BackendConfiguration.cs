using Polhem.Definition.Logging;
using System.ComponentModel;
using Polhem.Definition.Attributes;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// Backend parameters and environment settings.
    /// </summary>
    [Description("Backend parameters and environment settings.")]
    [TreeNode("Backend")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class BackendConfiguration
    {
        /// <summary>
        /// Logging options for configuring log parameters.
        /// </summary>
        [Category("Logging")]
        [Description("Provides logging options, such as log level and output format.")]
        [Browsable(false)]
        public LogOptions LogOptions { get; set; } = new LogOptions();

        /// <summary>
        /// Encryption key settings.
        /// </summary>
        [Category("Security")]
        [Description("Encryption key settings.")]
        [Browsable(false)]
        public SecurityKeySettings SecurityKeySettings { get; set; } = new SecurityKeySettings();

        /// <summary>
        /// Backend replaceable components.
        /// </summary>
        [Category("Components")]
        [Description("Backend replaceable components.")]
        [Browsable(false)]
        public BackendComponents Components { get; set; } = new BackendComponents();

        /// <summary>
        /// Cache-notify poller options (database-backed cache invalidation).
        /// </summary>
        [Category("CacheNotify")]
        [Description("Cache-notify poller options for database-backed cache invalidation.")]
        [Browsable(false)]
        public CacheNotifyOptions CacheNotifyOptions { get; set; } = new CacheNotifyOptions();

        /// <summary>
        /// Audit-trail (data-history) logging options. Disabled by default.
        /// </summary>
        [Category("AuditLog")]
        [Description("Audit-trail (data-history) logging options.")]
        [Browsable(false)]
        public AuditLogOptions AuditLogOptions { get; set; } = new AuditLogOptions();

        /// <summary>
        /// Gets or sets the expired-session cleanup settings.
        /// </summary>
        /// <remarks>
        /// Kept here alongside <see cref="CacheNotifyOptions"/> rather than under
        /// <see cref="BackgroundServiceConfiguration"/>: <c>AddPolhemFramework</c> receives this object, and
        /// a hosted service can only be registered from settings it can actually see at that
        /// point.
        /// </remarks>
        [Category("Backend")]
        [Description("Expired session cleanup settings. Read when the host starts; a change takes effect after a restart.")]
        public SessionCleanupOptions SessionCleanupOptions { get; set; } = new SessionCleanupOptions();

        /// <summary>
        /// Gets or sets the IANA time zone id applied to a session when the user has no
        /// <c>st_user.time_zone</c> of their own. An empty value means UTC.
        /// </summary>
        /// <remarks>
        /// The default is <c>Asia/Taipei</c>. Deployments outside that zone should set this
        /// explicitly, or set it to an empty string to use UTC, which is what the conversion layer
        /// does for a blank zone.
        /// </remarks>
        [Category("Localization")]
        [Description("IANA time zone id applied when a user has no time zone of their own. Empty means UTC.")]
        [DefaultValue("Asia/Taipei")]
        public string DefaultTimeZone { get; set; } = "Asia/Taipei";

        /// <summary>
        /// Gets or sets the id of the group's head company. Required when
        /// <see cref="CommonConfiguration.IsGroupDeployment"/> is <c>true</c>, and not used otherwise.
        /// </summary>
        /// <remarks>
        /// The company must exist and be enabled, or the host does not start. Letter case does not matter.
        /// </remarks>
        [Category("Group")]
        [Description("Id of the group's head company; required for a group deployment and not used otherwise. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue("")]
        public string HeadCompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the companies of the group share one company database or have one each. Required when
        /// <see cref="CommonConfiguration.IsGroupDeployment"/> is <c>true</c>, and not used otherwise.
        /// </summary>
        /// <remarks>
        /// It states how the deployment is meant to be laid out and moves no data. A host whose companies are stored
        /// another way does not start.
        /// </remarks>
        [Category("Group")]
        [Description("Whether the group's companies share one company database (single) or have one each (multiple); required for a group deployment and not used otherwise. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(GroupDatabaseMode.None)]
        public GroupDatabaseMode GroupDatabaseMode { get; set; } = GroupDatabaseMode.None;

        /// <summary>
        /// Object description.
        /// </summary>
        public override string ToString()
        {
            return GetType().Name;
        }
    }
}
