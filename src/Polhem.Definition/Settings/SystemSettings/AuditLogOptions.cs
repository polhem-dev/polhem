using System.ComponentModel;
using Polhem.Definition.Attributes;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// Options for the audit-trail (data-history) logging subsystem, consumed by the audit log
    /// writer registered in <c>AddPolhemFramework</c>. Disabled by default — enabling it is an
    /// explicit opt-in, so existing deployments see zero behavioural change.
    /// </summary>
    [Description("Options for the audit-trail (data-history) logging subsystem.")]
    [TreeNode("AuditLog")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class AuditLogOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether audit-trail logging is enabled. Disabled by
        /// default; when disabled every consumer receives the no-op writer.
        /// </summary>
        [Category("AuditLog")]
        [Description("Whether audit-trail logging is enabled. Disabled by default (opt-in). Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(false)]
        public bool Enabled { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the background batch writer is used. When
        /// false, writes run synchronously — the correct choice for hosts without an
        /// <c>IHost</c> (for example an in-process local deployment) where a hosted service
        /// never starts.
        /// </summary>
        [Category("AuditLog")]
        [Description("Whether to use the background batch writer. When false, writes run synchronously (for hosts without an IHost). Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(true)]
        public bool UseBackgroundWriter { get; set; } = true;

        /// <summary>
        /// Gets or sets the bounded in-memory queue capacity for the background writer. When the
        /// queue is full, writes degrade to synchronous instead of dropping the entry. When the log
        /// database rejects a batch, its entries are retried one at a time; those it still rejects,
        /// and the rest of the batch once two in a row fail, are spilled to <see cref="FileFallbackPath"/>
        /// when one is set, and are otherwise lost after being logged at error level.
        /// </summary>
        [Category("AuditLog")]
        [Description("Bounded in-memory queue capacity for the background writer. When full, writes degrade to synchronous. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(10000)]
        public int QueueCapacity { get; set; } = 10000;

        /// <summary>
        /// Gets or sets the maximum number of entries drained and inserted per batch by the
        /// background writer.
        /// </summary>
        [Category("AuditLog")]
        [Description("Maximum number of entries inserted per batch by the background writer. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(100)]
        public int BatchSize { get; set; } = 100;

        /// <summary>
        /// Gets or sets an optional file path to spill entries to when the log database is
        /// unavailable, so they are not lost. Empty disables the file fallback.
        /// </summary>
        [Category("AuditLog")]
        [Description("Optional file path to spill entries to when the log database is unavailable. Empty disables the fallback. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue("")]
        public string FileFallbackPath { get; set; } = string.Empty;

        /// <summary>Gets or sets a value indicating whether login records are captured.</summary>
        [Category("AuditLog")]
        [Description("Whether login records are captured. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(true)]
        public bool LoginEnabled { get; set; } = true;

        /// <summary>Gets or sets a value indicating whether data-change records are captured.</summary>
        [Category("AuditLog")]
        [Description("Whether data-change records are captured. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(true)]
        public bool ChangeEnabled { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether read/access records are captured. Opt-in (off
        /// by default) because read volume is high.
        /// </summary>
        [Category("AuditLog")]
        [Description("Whether read/access records are captured. Opt-in (off by default) due to volume. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(false)]
        public bool AccessEnabled { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether anomaly records (API + DB errors, timeouts, slow
        /// executions) are captured. Volume is naturally low (anomalies only). Off by default.
        /// </summary>
        [Category("AuditLog")]
        [Description("Whether anomaly records (API + DB errors / timeouts / slow) are captured. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(false)]
        public bool AnomalyEnabled { get; set; }

        /// <summary>
        /// Gets or sets the elapsed-time threshold in milliseconds above which a completed API call
        /// is recorded as a <c>Slow</c> anomaly. A value less than or equal to 0 disables the
        /// API slow check.
        /// </summary>
        [Category("AuditLog")]
        [Description("Elapsed-time threshold (ms) above which an API call is recorded as Slow. <=0 disables. Read when the host starts; a change takes effect after a restart.")]
        [DefaultValue(3000)]
        public int ApiSlowThresholdMs { get; set; } = 3000;

        /// <summary>
        /// Object description.
        /// </summary>
        public override string ToString()
        {
            return GetType().Name;
        }
    }
}
