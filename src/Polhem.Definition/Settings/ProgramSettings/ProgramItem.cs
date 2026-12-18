using System.ComponentModel;
using System.Xml.Serialization;
using Polhem.Definition.Attributes;
using Polhem.Core.Collections;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// A program item.
    /// </summary>
    [Description("Program item.")]
    [TreeNode("{0} - {1}", "ProgId,DisplayName")]
    public sealed class ProgramItem : KeyCollectionItem
    {
        #region Constructors

        /// <summary>
        /// Initializes a new instance of <see cref="ProgramItem"/>.
        /// </summary>
        public ProgramItem()
        { }

        /// <summary>
        /// Initializes a new instance of <see cref="ProgramItem"/>.
        /// </summary>
        /// <param name="progId">The program ID.</param>
        /// <param name="displayName">The display name.</param>
        public ProgramItem(string progId, string displayName)
        {
            this.ProgId = progId;
            DisplayName = displayName;
        }

        #endregion

        /// <summary>
        /// Gets or sets the program ID.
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
        /// Gets or sets the display name.
        /// </summary>
        [XmlAttribute]
        [Description("Display name.")]
        [Category(PropertyCategories.Data)]
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the assembly-qualified type name of the business object
        /// bound to this program. When empty, the framework falls back to the
        /// base form business object.
        /// </summary>
        /// <remarks>
        /// Expected format: <c>"Namespace.Type, AssemblyName"</c>
        /// (e.g. <c>"MyErp.Business.WorkOrderBo, MyErp.Business"</c>).
        /// Named after the role (the BO that handles this program) — matches the
        /// <see cref="BackendComponents"/> convention of using role names for type-name
        /// configuration properties.
        /// <para>
        /// Empty means "declare nothing", which is why it falls back. A name that is present but
        /// will not load, or that does not derive from the expected business object, throws — the
        /// same rule <see cref="Repository"/> follows.
        /// </para>
        /// </remarks>
        [XmlAttribute]
        [Description("Business object bound to this program (assembly-qualified type name).")]
        [DefaultValue("")]
        [Category("Components")]
        public string BusinessObject { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the assembly-qualified type name of the repository bound
        /// to this program. When empty, the framework falls back to the base data
        /// form repository.
        /// </summary>
        /// <remarks>
        /// Same format and naming rule as <see cref="BusinessObject"/>:
        /// <c>"Namespace.Type, AssemblyName"</c>.
        /// <para>
        /// The named type must derive from <c>DataFormRepository</c>, and as with
        /// <see cref="BusinessObject"/> a name that will not load is <b>never</b> tolerated — the
        /// factory throws rather than degrading to the default. Data access has no harmless
        /// degraded mode: silently substituting the generic repository would run a custom program's
        /// reads and writes through logic its author replaced on purpose.
        /// </para>
        /// <para>
        /// Left empty for the reserved progIds. Their business objects are not schema-driven CRUD
        /// and reach data through the framework repositories instead.
        /// </para>
        /// </remarks>
        [XmlAttribute]
        [Description("Repository bound to this program (assembly-qualified type name).")]
        [DefaultValue("")]
        [Category("Components")]
        public string Repository { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the actions this function offers. An action it does not offer is refused whatever the
        /// grants say; <see cref="PermissionActions.None"/> offers nothing.
        /// </summary>
        /// <remarks>
        /// This is a fact about the code: a report offers no Delete. Which of the offered actions a user may perform
        /// is decided by the grants on the permission model the function belongs to (see
        /// <see cref="ComposedPermissionModels"/>).
        /// </remarks>
        [XmlAttribute]
        [Description("Actions this program offers.")]
        [DefaultValue(PermissionActions.None)]
        [Category(PropertyCategories.Data)]
        public PermissionActions Actions { get; set; } = PermissionActions.None;

        /// <summary>
        /// Returns a string representation of this object.
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return $"{this.ProgId} - {this.DisplayName}";
        }
    }
}
