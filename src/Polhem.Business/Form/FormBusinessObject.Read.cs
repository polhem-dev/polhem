using System.Data;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Filters;
using Polhem.Definition.Forms;
using Polhem.Definition.Paging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Definition.Sorting;

namespace Polhem.Business.Form
{
    /// <summary>
    /// The read side: list, lookup, new-row skeleton and single-record fetch.
    /// </summary>
    /// <remarks>
    /// Separated from the write side because none of it goes through the before/after hooks or the
    /// plugin pipeline — a reader looking for "what happens on save" should not have to pass through here.
    /// </remarks>
    public partial class FormBusinessObject
    {
        /// <summary>
        /// Retrieves list-view rows by executing the FormSchema-driven SELECT statement
        /// for <see cref="BusinessObject.ProgId"/>.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// <para>
        /// When <see cref="GetListArgs.Paging"/> is <c>null</c> the call is served as the first page of
        /// <see cref="PagingOptions.MaxPageSize"/> rows, so no request reads a whole table. The result
        /// then carries <see cref="GetListResult.Paging"/>, whose <see cref="PagingInfo.HasMore"/> tells
        /// the caller that rows were left out. Set <c>Paging</c> to page through larger result sets.
        /// </para>
        /// <para>
        /// A paged read needs a deterministic order: without <see cref="GetListArgs.SortFields"/> the
        /// master table's <c>sys_no</c> is used, and a table without one requires an explicit sort.
        /// </para>
        /// <para>
        /// Filter and sort fields must be fields the form's table declares; any other name, and any
        /// <see cref="Polhem.Definition.ProtectedFields"/> column, is refused.
        /// </para>
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated)]
        public virtual GetListResult GetList(GetListArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            Authorize(PermissionActions.Read);

            var filter = CombineWithScope(args.Filter, ResolveScopeFilter(PermissionActions.Read));
            var paging = args.Paging ?? new PagingOptions { PageSize = PagingOptions.MaxPageSize };
            var repository = CreateDataFormRepository(ProgId);
            var listResult = repository.GetList(args.SelectFields, filter, args.SortFields, paging);

            return new GetListResult
            {
                Table = listResult.Table,
                Paging = listResult.Paging,
            };
        }

        /// <summary>
        /// Retrieves lookup candidate rows for picker windows that reference this form.
        /// The projection is the server-resolved lookup field set
        /// (see <see cref="FormSchema.GetLookupFields"/>) prefixed with <c>sys_rowid</c>;
        /// the caller cannot widen it.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// <para>
        /// Unlike <see cref="GetList"/>, this action is intentionally not gated by the
        /// form's <c>Read</c> permission: a user who may not browse the target form's
        /// list still needs to pick a reference value from it. Exposure is bounded by
        /// the <see cref="FormSchema.LookupFields"/> declaration.
        /// </para>
        /// <para>
        /// Record scope still applies: the candidates are limited to the rows the caller's
        /// <c>Read</c> scope on the form's permission model covers, the same rows
        /// <see cref="GetList"/> would return. A caller with no <c>Read</c> grant on that model
        /// therefore sees no candidates. A business object whose lookup must offer every row
        /// opts out by overriding <see cref="LookupAppliesRecordScope"/>.
        /// </para>
        /// <para>
        /// Candidates are ordered by the first lookup field that can be sorted; the caller cannot choose the order.
        /// </para>
        /// <para>
        /// Override <see cref="GetLookupFilter"/> to constrain the candidate rows further (e.g.
        /// active records only). <see cref="ResolveRelationRow"/>, which another form's
        /// <see cref="FieldValueChange"/> uses to read a picked row, applies the same filter and record scope; a
        /// business object that overrides this method itself to narrow the candidates must override that one too. When <see cref="GetLookupArgs.Paging"/> is <c>null</c> a
        /// default page size of 100 is applied.
        /// </para>
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated)]
        public virtual GetLookupResult GetLookup(GetLookupArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            return ReadLookup(args);
        }

        /// <summary>
        /// Reads the candidates of <see cref="GetLookup"/>.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Separate from the action, so that a framework form that adds candidates does not declare the action a second time.
        /// </remarks>
        private protected virtual GetLookupResult ReadLookup(GetLookupArgs args)
        {
            var schema = DefineAccess.GetFormSchema(ProgId);
            var lookupFields = schema.GetLookupFields();
            var selectFields = string.Join(",",
                lookupFields.Select(f => f.FieldName).Prepend(SysFields.RowId));
            var filter = CombineWithScope(
                CombineWithScope(BuildLookupSearchFilter(lookupFields, args.SearchText), GetLookupFilter()),
                LookupAppliesRecordScope ? ResolveScopeFilter(PermissionActions.Read) : null);
            var paging = args.Paging ?? new PagingOptions { PageSize = DefaultLookupPageSize };

            var repository = CreateDataFormRepository(ProgId);
            var listResult = repository.GetList(selectFields, filter, BuildLookupSort(lookupFields), paging);

            return new GetLookupResult
            {
                Table = listResult.Table,
                Paging = listResult.Paging,
            };
        }

        /// <summary>
        /// Override to constrain lookup candidate rows with a business filter
        /// (e.g. active records only). The default returns <c>null</c> (no constraint);
        /// a non-null filter is AND-combined with the search filter.
        /// </summary>
        protected virtual FilterNode? GetLookupFilter() => null;

        /// <summary>
        /// Gets whether <see cref="GetLookup"/> limits its candidates to the caller's <c>Read</c>
        /// record scope. The default is <c>true</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Override and return <c>false</c> only for a form whose rows every user may pick, whatever
        /// record scope they have — a shared master such as a unit or currency list. The lookup then
        /// returns every row that <see cref="GetLookupFilter"/> and the search text admit, to any
        /// authenticated caller, including rows outside the caller's own, department or subtree scope.
        /// </para>
        /// </remarks>
        protected virtual bool LookupAppliesRecordScope => true;

        /// <summary>
        /// Builds the OR-combined LIKE filter that matches <paramref name="searchText"/>
        /// against the string-typed lookup fields; <c>null</c> when the text is empty or
        /// no string-typed field exists.
        /// </summary>
        private static FilterNode? BuildLookupSearchFilter(
            IReadOnlyList<FormField> lookupFields, string searchText)
        {
            if (StringUtilities.IsEmpty(searchText)) { return null; }

            var conditions = lookupFields
                .Where(f => f.DbType == FieldDbType.String)
                .Select(f => (FilterNode)FilterCondition.Contains(f.FieldName, searchText))
                .ToArray();
            return conditions.Length switch
            {
                0 => null,
                1 => conditions[0],
                _ => FilterGroup.Any(conditions),
            };
        }

        /// <summary>
        /// Orders lookup candidates by the first lookup field the databases can sort, so a user reads them by
        /// what the picker shows rather than by creation order.
        /// </summary>
        /// <remarks>
        /// Oracle cannot order by a <see cref="FieldDbType.Text"/> column, which it stores as a CLOB. With no
        /// sortable field the result is <c>null</c>, and the repository applies its default paging sort.
        /// </remarks>
        private static SortFieldCollection? BuildLookupSort(IReadOnlyList<FormField> lookupFields)
        {
            var field = lookupFields.FirstOrDefault(f => f.DbType is not (FieldDbType.Text or FieldDbType.Binary));
            return field == null ? null : [new SortField(field.FieldName, SortDirection.Asc)];
        }

        /// <summary>
        /// Default page size applied to lookup queries when the caller omits paging,
        /// so an unbounded lookup never loads a large table into memory.
        /// </summary>
        private protected const int DefaultLookupPageSize = 100;

        /// <summary>
        /// Returns a blank <c>DataSet</c> skeleton seeded with FormSchema
        /// defaults and a server-issued <c>sys_rowid</c>.
        /// </summary>
        /// <remarks>
        /// A field with a <see cref="Polhem.Definition.Forms.FormField.DefaultValueExpression"/> takes the
        /// expression's value, which replaces its literal
        /// <see cref="Polhem.Definition.Forms.FormField.DefaultValue"/> and its per-type seed.
        /// </remarks>
        /// <param name="args">The input arguments.</param>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated)]
        public virtual GetNewDataResult GetNewData(GetNewDataArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            Authorize(PermissionActions.Read);

            var repository = CreateDataFormRepository(ProgId);
            // The user's zone travels as an argument rather than being resolved from ambient state:
            // this code path is shared with the client, and a helper that reads its zone from
            // somewhere invisible behaves differently on each side (ADR-032 D13).
            // `Get` yields null when the token has no session — blank then means UTC, which is the
            // defined fallback; adopting the server machine's zone instead is what D4 rules out.
            var timeZoneId = ResolveSessionTimeZone();
            var dataSet = repository.GetNewData(timeZoneId);
            RuleProcessor.ApplyNewRowDefaults(DefineAccess.GetFormSchema(ProgId), dataSet, timeZoneId);

            return new GetNewDataResult { DataSet = dataSet };
        }

        /// <summary>
        /// Loads a single master row (and its details) by <c>RowId</c>.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated)]
        public virtual GetDataResult GetData(GetDataArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            Authorize(PermissionActions.Read);

            var repository = CreateDataFormRepository(ProgId);
            var dataSet = repository.GetData(args.RowId, ResolveScopeFilter(PermissionActions.Read));

            // Record the detail view (who viewed which record). Opt-in and best-effort; field-level
            // detail is intentionally not recorded — a detail view loads the whole record.
            if (dataSet != null && AccessAuditEnabled())
                WriteAccessAudit(args.RowId, AuditProgId + ".GetData");

            return new GetDataResult { DataSet = dataSet };
        }
    }
}
