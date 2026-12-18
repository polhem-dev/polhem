namespace Polhem.Definition.Identity
{
    /// <summary>
    /// A permission model a company defines, loaded from <c>st_permission_model</c>.
    /// <see cref="Polhem.Definition.Settings.ComposedPermissionModels"/> lets it replace the model of the
    /// <see cref="Polhem.Definition.Settings.PermissionModels"/> definition with the same id.
    /// </summary>
    /// <param name="ModelId">The permission model id (<c>st_permission_model.model_id</c>).</param>
    /// <param name="DisplayName">The display name (<c>st_permission_model.display_name</c>).</param>
    public sealed record PermissionModelRow(string ModelId, string DisplayName);
}
