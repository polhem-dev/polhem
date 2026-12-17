namespace Polhem.Hosting.Database
{
    /// <summary>
    /// What <see cref="DefinitionImporter.Import"/> did with one definition.
    /// </summary>
    public enum DefinitionImportOutcome
    {
        /// <summary>The common database had no row for the definition; one was written.</summary>
        Added,

        /// <summary>The stored row differed from the definition and was replaced.</summary>
        Changed,

        /// <summary>The stored row already matched the definition and was left as it was.</summary>
        Unchanged,
    }
}
