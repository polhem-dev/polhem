using Polhem.Definition.Settings;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An action a company's permission model can be granted, loaded from <c>st_permission_model_rule</c>, with
    /// the record scope a grant of <see cref="ScopeStrategy.Inherit"/> resolves to.
    /// </summary>
    /// <param name="ModelId">The permission model id (<c>st_permission_model_rule.model_id</c>).</param>
    /// <param name="Action">The single action (<c>st_permission_model_rule.action</c>).</param>
    /// <param name="Scope">The default record scope of the action (<c>st_permission_model_rule.scope</c>).</param>
    public sealed record PermissionModelRuleRow(string ModelId, PermissionActions Action, ScopeStrategy Scope);
}
