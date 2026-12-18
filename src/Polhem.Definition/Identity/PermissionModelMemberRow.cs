namespace Polhem.Definition.Identity
{
    /// <summary>
    /// A function a company puts in a permission model, loaded from <c>st_permission_model_member</c>.
    /// <see cref="Polhem.Definition.Settings.ComposedPermissionModels"/> gives it precedence over the membership
    /// the <see cref="Polhem.Definition.Settings.PermissionModels"/> definition declares.
    /// </summary>
    /// <param name="ModelId">The permission model id (<c>st_permission_model_member.model_id</c>).</param>
    /// <param name="ProgId">The ProgId of the function (<c>st_permission_model_member.prog_id</c>).</param>
    public sealed record PermissionModelMemberRow(string ModelId, string ProgId);
}
