using Polhem.Definition.Settings;

namespace Polhem.Business.UnitTests.Fakes
{
    /// <summary>
    /// Gives every company the models composed from <see cref="Definition"/> alone, with no registered function and no
    /// company models.
    /// </summary>
    internal sealed class FakePermissionModelService : IPermissionModelService
    {
        /// <summary>The permission model definition the result is composed from; none when <c>null</c>.</summary>
        public PermissionModels? Definition { get; init; }

        public ComposedPermissionModels? Get(string companyId)
            => ComposedPermissionModels.Compose(new ProgramSettings(), Definition ?? new PermissionModels(), null, null);
    }
}
