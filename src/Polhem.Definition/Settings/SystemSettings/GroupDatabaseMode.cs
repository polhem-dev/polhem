using System.Xml.Serialization;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// How the companies of a group deployment are laid out over the company databases.
    /// </summary>
    public enum GroupDatabaseMode
    {
        /// <summary>
        /// Not stated: the value of a deployment that is not a group. A group deployment has to choose one of the others.
        /// </summary>
        [XmlEnum("none")]
        None = 0,

        /// <summary>
        /// Every company of the group shares one company database.
        /// </summary>
        [XmlEnum("single")]
        Single = 1,

        /// <summary>
        /// Every company of the group has a company database of its own.
        /// </summary>
        [XmlEnum("multiple")]
        Multiple = 2
    }
}
