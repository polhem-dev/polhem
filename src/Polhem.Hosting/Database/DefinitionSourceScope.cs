namespace Polhem.Hosting.Database
{
    /// <summary>
    /// What <see cref="DefinitionSource"/> reads besides the folder's own definitions.
    /// </summary>
    internal sealed class DefinitionSourceScope
    {
        /// <summary>Gets or initializes whether the framework's defaults fill in what the folder lacks.</summary>
        public bool IncludeDefaults { get; init; } = true;

        /// <summary>Gets or initializes whether the folder's <c>SystemSettings.xml</c> and <c>DatabaseSettings.xml</c>
        /// are read, and required.</summary>
        public bool IncludeSettings { get; init; } = true;
    }
}
