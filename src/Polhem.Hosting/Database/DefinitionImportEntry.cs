using Polhem.Definition;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// One definition <see cref="DefinitionImporter.Import"/> compared with the common database.
    /// </summary>
    public sealed class DefinitionImportEntry
    {
        /// <summary>
        /// Gets the kind of definition.
        /// </summary>
        public DefineType DefineType { get; init; }

        /// <summary>
        /// Gets the definition's key within its kind, or an empty string for a definition there is one of: the
        /// progId of a form schema, the layout id of a form layout, <c>category.table</c> for a table schema, and
        /// <c>language.namespace</c> for a language resource.
        /// </summary>
        public string DefineKey { get; init; } = string.Empty;

        /// <summary>
        /// Gets whether the stored row was added, changed or left unchanged. In a dry run nothing is written, and the
        /// outcome says what an import would do.
        /// </summary>
        public DefinitionImportOutcome Outcome { get; init; }
    }
}
