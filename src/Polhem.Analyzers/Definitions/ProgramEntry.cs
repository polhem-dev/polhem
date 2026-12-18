using System.Xml.Linq;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// A function registered in <c>ProgramSettings.xml</c>.
    /// </summary>
    internal sealed class ProgramEntry
    {
        /// <summary>
        /// Initializes a new instance of <see cref="ProgramEntry"/>.
        /// </summary>
        /// <param name="progId">The function's ProgId.</param>
        /// <param name="actionsAttribute">The <c>Actions</c> attribute, or <c>null</c> when absent.</param>
        /// <param name="actions">The actions the function offers.</param>
        public ProgramEntry(string progId, XAttribute? actionsAttribute, IReadOnlyList<string> actions)
        {
            ProgId = progId;
            ActionsAttribute = actionsAttribute;
            Actions = actions;
        }

        /// <summary>
        /// Gets the function's ProgId.
        /// </summary>
        public string ProgId { get; }

        /// <summary>
        /// Gets the <c>Actions</c> attribute, or <c>null</c> when absent.
        /// </summary>
        public XAttribute? ActionsAttribute { get; }

        /// <summary>
        /// Gets the actions the function offers.
        /// </summary>
        public IReadOnlyList<string> Actions { get; }
    }
}
