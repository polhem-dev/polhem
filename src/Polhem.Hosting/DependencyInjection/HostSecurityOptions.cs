namespace Polhem.Hosting.DependencyInjection
{
    /// <summary>
    /// The security switches a host keeps for itself when it reads its settings from the common database.
    /// </summary>
    /// <remarks>
    /// A single save of the shared row would otherwise turn debug mode on, or widen the deserialization allowlist, for
    /// every host at once, so these two come from each host, and the host refuses stored
    /// <see cref="Polhem.Definition.Settings.SystemSettings"/> that set them. This does not make the row safe to
    /// expose: it also names the component types every host loads, so write access to it is deployment authority. A
    /// host that reads its settings from its definition folder sets the two in <c>SystemSettings.xml</c> as before.
    /// </remarks>
    public sealed class HostSecurityOptions
    {
        /// <summary>
        /// Gets or sets whether the host runs in debug mode. See <see cref="Polhem.Definition.Settings.CommonConfiguration.IsDebugMode"/>.
        /// </summary>
        public bool IsDebugMode { get; set; }

        /// <summary>
        /// Gets or sets the namespaces added to the deserialization allowlist, separated by <c>|</c>. See
        /// <see cref="Polhem.Definition.Settings.CommonConfiguration.AllowedTypeNamespaces"/>.
        /// </summary>
        public string AllowedTypeNamespaces { get; set; } = string.Empty;
    }
}
