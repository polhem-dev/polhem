namespace Polhem.Tests.Shared
{
    /// <summary>
    /// A <see cref="SharedDbFixture"/> whose permission checks admit every call (<see cref="PermitAllPermissions"/>),
    /// for a test class that touches the shared databases and is not about permissions.
    /// </summary>
    public sealed class PermittedSharedDbFixture : PolhemTestFixture
    {
        /// <summary>
        /// Creates the fixture with <see cref="PolhemTestFixtureBuilder.UseSharedDatabases"/> and
        /// <see cref="PolhemTestFixtureBuilder.PermitAllPermissions"/>.
        /// </summary>
        public PermittedSharedDbFixture() : base(b => b.UseSharedDatabases().PermitAllPermissions()) { }
    }
}
