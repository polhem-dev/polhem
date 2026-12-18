namespace Polhem.Tests.Shared
{
    /// <summary>
    /// A <see cref="PolhemTestFixture"/> whose permission checks admit every call (<see cref="PermitAllPermissions"/>),
    /// for a test class that is not about permissions.
    /// </summary>
    public sealed class PermittedTestFixture : PolhemTestFixture
    {
        /// <summary>
        /// Creates the fixture with <see cref="PolhemTestFixtureBuilder.PermitAllPermissions"/>.
        /// </summary>
        public PermittedTestFixture() : base(b => b.PermitAllPermissions()) { }
    }
}
