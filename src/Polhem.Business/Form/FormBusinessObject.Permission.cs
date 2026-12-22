using System.Data;
using Polhem.Core.Exceptions;
using Polhem.Definition.Filters;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Language;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Permission-gate half of FormBusinessObject: the layer-1 action gate and the read-side record
    /// scope filter. The save path's record-scope checks are in <c>FormBusinessObject.WriteScope.cs</c>.
    /// </summary>
    public partial class FormBusinessObject
    {
        #region Authorization (layer-1 model + action gate)

        // The order in which write actions are evaluated. Layer one does not consider record
        // scope, so one check per action is enough — checking it per row would give the same answer.
        private static readonly PermissionActions[] s_writeActions =
            { PermissionActions.Create, PermissionActions.Update, PermissionActions.Delete };

        // The composed model this form resolves to in the current company, looked up once per business object.
        private (string ModelId, PermissionActions Grantable)? _permissionBinding;

        /// <summary>
        /// Resolves this form's permission model and the actions a call on it can be granted, from the permission
        /// models the company runs on (<see cref="IPermissionModelService"/>). When the service has no models for the
        /// session's company (no company entered, or one it does not know), the form is its own model and offers
        /// nothing, so every check refuses.
        /// </summary>
        private (string ModelId, PermissionActions Grantable) PermissionBinding
        {
            get
            {
                if (_permissionBinding is { } binding) { return binding; }
                var models = Services.GetRequiredService<IPermissionModelService>().Get(CompanyScope.CompanyId ?? string.Empty);
                binding = models == null
                    ? (ProgId, PermissionActions.None)
                    : (models.GetModelId(ProgId), models.GetGrantableActions(ProgId));
                _permissionBinding = binding;
                return binding;
            }
        }

        /// <summary>
        /// Gets the id of the permission model that controls this form in the current company.
        /// </summary>
        private string PermissionModelId => PermissionBinding.ModelId;

        // Layer one: the form offers the action (and its model can grant everything the form offers), and one of the
        // caller's roles holds the action on the model.
        private bool IsPermitted(PermissionActions action, ICompanyAuthorizationService authorization)
        {
            var (modelId, grantable) = PermissionBinding;
            return grantable.HasFlag(action) && authorization.Can(CompanyScope, modelId, action);
        }

        /// <summary>
        /// Enforces the layer-1 permission check for <paramref name="action"/>: the form must offer the action and the
        /// caller must hold it on the form's permission model.
        /// </summary>
        /// <param name="action">The single <see cref="PermissionActions"/> flag to require.</param>
        /// <exception cref="ForbiddenException">The form does not offer the action or the caller is not granted it.</exception>
        private protected void Authorize(PermissionActions action)
        {
            var authorization = Services.GetRequiredService<ICompanyAuthorizationService>();
            if (!IsPermitted(action, authorization))
                throw new ForbiddenException(PolhemMessages.PermissionDenied, "Permission denied: '{0}' on model '{1}'.", action, PermissionModelId);
        }

        /// <summary>
        /// Refuses the call unless the caller is permitted at least one of <paramref name="actions"/>.
        /// </summary>
        private void AuthorizeAny(params PermissionActions[] actions)
        {
            var authorization = Services.GetRequiredService<ICompanyAuthorizationService>();
            if (actions.Any(action => IsPermitted(action, authorization))) { return; }
            var required = actions.Aggregate(PermissionActions.None, (all, action) => all | action);
            throw new ForbiddenException(PolhemMessages.PermissionDenied, "Permission denied: '{0}' on model '{1}'.", required, PermissionModelId);
        }

        /// <summary>
        /// Resolves the layer-2 record-scope read filter for <paramref name="action"/> on this form's
        /// permission model. Returns <c>null</c> when the effective scope is unrestricted.
        /// </summary>
        /// <param name="action">The action whose read scope is resolved (typically <c>Read</c>).</param>
        private protected FilterNode? ResolveScopeFilter(PermissionActions action)
        {
            var schema = DefineAccess.GetFormSchema(ProgId);
            var resolver = Services.GetRequiredService<IScopeResolver>();
            return resolver.ResolveFilter(CompanyScope, PermissionModelId, action, schema);
        }

        /// <summary>
        /// AND-combines the caller-supplied list filter with the record-scope filter (either may be <c>null</c>).
        /// </summary>
        private static FilterNode? CombineWithScope(FilterNode? clientFilter, FilterNode? scopeFilter)
        {
            if (scopeFilter == null) { return clientFilter; }
            if (clientFilter == null) { return scopeFilter; }
            return FilterGroup.All(scopeFilter, clientFilter);
        }

        /// <summary>
        /// Enforces the layer-1 permission check for a Save by deriving the required actions
        /// from each row's <c>RowState</c> (Added→Create / Modified→Update / Deleted→Delete)
        /// and verifying every distinct action present in the DataSet.
        /// </summary>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <exception cref="ForbiddenException">The caller lacks one of the required actions.</exception>
        private void AuthorizeSave(DataSet dataSet)
        {
            var required = CollectRowStateActions(dataSet);
            if (required == PermissionActions.None) { return; }

            var authorization = Services.GetRequiredService<ICompanyAuthorizationService>();

            // s_writeActions holds only non-zero flags, so None is a safe "no denial" sentinel.
            var denied = s_writeActions.FirstOrDefault(
                action => required.HasFlag(action) && !IsPermitted(action, authorization));
            if (denied != PermissionActions.None)
                throw new ForbiddenException(PolhemMessages.PermissionDenied, "Permission denied: '{0}' on model '{1}'.", denied, PermissionModelId);
        }

        /// <summary>
        /// OR-merges the <see cref="PermissionActions"/> implied by every row's <c>RowState</c>
        /// across all tables in the DataSet.
        /// </summary>
        private static PermissionActions CollectRowStateActions(DataSet dataSet)
        {
            var actions = PermissionActions.None;
            foreach (DataTable table in dataSet.Tables)
            {
                foreach (DataRow row in table.Rows)
                {
                    actions |= row.RowState switch
                    {
                        DataRowState.Added => PermissionActions.Create,
                        DataRowState.Modified => PermissionActions.Update,
                        DataRowState.Deleted => PermissionActions.Delete,
                        _ => PermissionActions.None,
                    };
                }
            }
            return actions;
        }

        #endregion
    }
}
