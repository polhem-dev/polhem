using System.Collections.Immutable;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// The program identifiers the framework registers at startup, which <c>ProgramSettings.xml</c> need not list.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: This list duplicates <c>Polhem.Business.ReservedProgIds</c>, which the analyzer cannot reference.
    /// <c>StartupRegisteredProgIdsSyncTests</c> asserts the two agree.
    /// </remarks>
    internal static class StartupRegisteredProgIds
    {
        /// <summary>
        /// All program identifiers the framework registers at startup.
        /// </summary>
        public static readonly ImmutableArray<string> All = ImmutableArray.Create("System", "AuditLog", "AuditRule", "PermissionModel", "Role", "User");
    }
}
