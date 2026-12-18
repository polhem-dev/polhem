using System.ComponentModel;
using Polhem.Definition.Attributes;
using Polhem.Core.Collections;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// The functions that belong to a permission model, keyed by ProgId.
    /// </summary>
    [Description("Permission model member collection.")]
    [TreeNode("Members", true)]
    public sealed class PermissionModelMemberCollection : KeyCollectionBase<PermissionModelMember>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="PermissionModelMemberCollection"/>.
        /// </summary>
        /// <remarks>
        /// Required by XmlSerializer's reflection-only deserialization path (AOT targets such as iOS
        /// create the collection via the public parameterless constructor).
        /// </remarks>
        public PermissionModelMemberCollection() : base()
        { }

        /// <summary>
        /// Initializes a new instance of <see cref="PermissionModelMemberCollection"/>.
        /// </summary>
        /// <param name="model">The owning permission model.</param>
        public PermissionModelMemberCollection(PermissionModel model) : base(model)
        { }
    }

    /// <summary>
    /// Extension methods for <see cref="PermissionModelMemberCollection"/>.
    /// </summary>
    public static class PermissionModelMemberCollectionExtensions
    {
        /// <summary>
        /// Adds a member function to the collection.
        /// </summary>
        /// <param name="collection">The collection to add to.</param>
        /// <param name="progId">The ProgId of the member function.</param>
        public static PermissionModelMember Add(this PermissionModelMemberCollection? collection, string progId)
        {
            ArgumentNullException.ThrowIfNull(collection);
            var member = new PermissionModelMember(progId);
            collection.Add(member);
            return member;
        }
    }
}
