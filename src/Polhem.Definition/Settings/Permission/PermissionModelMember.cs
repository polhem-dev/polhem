using System.ComponentModel;
using System.Xml.Serialization;
using Polhem.Definition.Attributes;
using Polhem.Core.Collections;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// A function that belongs to a permission model, named by its ProgId. Keyed by <see cref="ProgId"/>.
    /// </summary>
    /// <remarks>
    /// A ProgId belongs to at most one model. When the definition lists it under several models, the first one in
    /// the registry claims it; see <see cref="ComposedPermissionModels"/>.
    /// </remarks>
    [Description("Permission model member.")]
    [TreeNode("{0}", "ProgId")]
    public sealed class PermissionModelMember : KeyCollectionItem
    {
        /// <summary>
        /// Initializes a new instance of <see cref="PermissionModelMember"/>.
        /// </summary>
        public PermissionModelMember()
        { }

        /// <summary>
        /// Initializes a new instance of <see cref="PermissionModelMember"/>.
        /// </summary>
        /// <param name="progId">The ProgId of the member function.</param>
        public PermissionModelMember(string progId)
        {
            ProgId = progId;
        }

        /// <summary>
        /// Gets or sets the ProgId of the member function. Also serves as the collection key.
        /// </summary>
        [XmlAttribute]
        [Description("Program ID.")]
        [Category(PropertyCategories.Data)]
        public string ProgId
        {
            get { return base.Key; }
            set { base.Key = value; }
        }

        /// <summary>
        /// Returns a string representation of this object.
        /// </summary>
        public override string ToString()
        {
            return ProgId;
        }
    }
}
