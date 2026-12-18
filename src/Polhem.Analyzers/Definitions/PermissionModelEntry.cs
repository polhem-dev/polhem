namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// A permission model of <c>PermissionModels.xml</c> that the composition keeps.
    /// </summary>
    internal sealed class PermissionModelEntry
    {
        /// <summary>
        /// Initializes a new instance of <see cref="PermissionModelEntry"/>.
        /// </summary>
        /// <param name="modelId">The model's id.</param>
        /// <param name="actions">The actions its rules can grant.</param>
        /// <param name="members">Its members, in document order.</param>
        public PermissionModelEntry(string modelId, ISet<string> actions, IReadOnlyList<PermissionModelMemberEntry> members)
        {
            ModelId = modelId;
            Actions = actions;
            Members = members;
        }

        /// <summary>
        /// Gets the model's id.
        /// </summary>
        public string ModelId { get; }

        /// <summary>
        /// Gets the actions its rules can grant.
        /// </summary>
        public ISet<string> Actions { get; }

        /// <summary>
        /// Gets its members, in document order.
        /// </summary>
        public IReadOnlyList<PermissionModelMemberEntry> Members { get; }
    }
}
