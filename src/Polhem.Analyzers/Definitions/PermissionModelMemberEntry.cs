using System.Xml.Linq;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// A member of a permission model in <c>PermissionModels.xml</c>.
    /// </summary>
    internal sealed class PermissionModelMemberEntry
    {
        /// <summary>
        /// Initializes a new instance of <see cref="PermissionModelMemberEntry"/>.
        /// </summary>
        /// <param name="progId">The member's ProgId.</param>
        /// <param name="attribute">The <c>ProgId</c> attribute, for reporting.</param>
        public PermissionModelMemberEntry(string progId, XAttribute attribute)
        {
            ProgId = progId;
            Attribute = attribute;
        }

        /// <summary>
        /// Gets the member's ProgId.
        /// </summary>
        public string ProgId { get; }

        /// <summary>
        /// Gets the <c>ProgId</c> attribute, for reporting.
        /// </summary>
        public XAttribute Attribute { get; }
    }
}
