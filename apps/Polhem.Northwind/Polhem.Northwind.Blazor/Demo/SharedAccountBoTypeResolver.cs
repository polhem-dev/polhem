using Polhem.Business;
using Polhem.Definition;

namespace Polhem.Northwind.Blazor.Demo;

/// <summary>
/// Replaces the business objects that could change a shared account with the demo site's own.
/// </summary>
/// <param name="inner">The resolver the backend registered.</param>
/// <remarks>
/// Done here rather than in <c>ProgramSettings.xml</c>, which the development hosts read as well. Every call that names
/// a program goes through the resolver, from <c>/api</c> and from the Blazor Server heads alike.
/// </remarks>
internal sealed class SharedAccountBoTypeResolver(IBoTypeResolver inner) : IBoTypeResolver
{
    private static readonly Dictionary<string, Type> s_demoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [SysProgIds.System] = typeof(DemoSystemBusinessObject),
        [SysProgIds.User] = typeof(DemoUserBusinessObject),
        [SysProgIds.Role] = typeof(DemoRoleBusinessObject),
        [SysProgIds.PermissionModel] = typeof(DemoPermissionModelBusinessObject),
    };

    /// <inheritdoc/>
    public Type Resolve(string progId) => Protect(progId, inner.Resolve(progId));

    /// <inheritdoc/>
    public Type Resolve(string customizeId, string progId) => Protect(progId, inner.Resolve(customizeId, progId));

    private static Type Protect(string progId, Type resolved)
    {
        if (!s_demoTypes.TryGetValue(progId, out var demoType)) { return resolved; }
        // A business object Northwind binds itself later would be dropped here without a word, so it fails instead.
        return resolved.IsAssignableFrom(demoType)
            ? demoType
            : throw new InvalidOperationException(
                $"'{progId}' is bound to '{resolved.FullName}', which '{demoType.FullName}' does not derive from. " +
                "Derive the demo site's business object from it.");
    }
}
