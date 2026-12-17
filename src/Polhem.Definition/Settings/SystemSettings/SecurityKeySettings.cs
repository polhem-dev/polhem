using System.ComponentModel;
using Polhem.Definition.Attributes;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// Encryption key settings for storing encryption information in configuration files.
    /// </summary>
    [Description("Encryption key settings.")]
    [TreeNode("Security Keys")]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class SecurityKeySettings
    {
        /// <summary>
        /// API transport key (encrypted with master key, base64 string).
        /// </summary>
        [Description("API transport key (encrypted with master key, base64 string). Read when the host starts; a change takes effect after a restart.")]
        [Category("Security")]
        [PasswordPropertyText(true)]
        public string ApiEncryptionKey { get; set; } = string.Empty;

        /// <summary>
        /// Cookie key (encrypted with master key, base64 string).
        /// </summary>
        [Description("Cookie key (encrypted with master key, base64 string). Read when the host starts; a change takes effect after a restart.")]
        [Category("Security")]
        [PasswordPropertyText(true)]
        public string CookieEncryptionKey { get; set; } = string.Empty;

        /// <summary>
        /// Config sensitive data encryption key (encrypted with master key, base64 string).
        /// </summary>
        [Description("Encryption key for sensitive data in config files (encrypted with master key, base64 string). Read when the host starts; a change takes effect after a restart.")]
        [Category("Security")]
        [PasswordPropertyText(true)]
        public string ConfigEncryptionKey { get; set; } = string.Empty;

        /// <summary>
        /// Database sensitive field encryption key (encrypted with master key, base64 string).
        /// </summary>
        [Description("Encryption key for sensitive fields in the database (encrypted with master key, base64 string). Read when the host starts; a change takes effect after a restart.")]
        [Category("Security")]
        [PasswordPropertyText(true)]
        public string DatabaseEncryptionKey { get; set; } = string.Empty;

        /// <summary>
        /// Object description.
        /// </summary>
        public override string ToString()
        {
            return GetType().Name;
        }
    }

}
