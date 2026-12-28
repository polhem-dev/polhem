using System.Data;
using Polhem.Business.AuditLog;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Paging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Microsoft.Extensions.Logging;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// The part of <see cref="UserBusinessObject"/> that lets accounts of a group's head company into its other companies.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: who may do what follows from the company of the session and never from an argument. The head company adds
    /// and deletes grants of the accounts it owns; any other company of its tenant turns the grants to itself on and off.
    /// Which company is the head company follows from the tenant (<see cref="CompanyInfo.IsHeadCompany"/>), and the
    /// repository checks it again.
    /// </remarks>
    public partial class UserBusinessObject
    {
        private const string AccessTable = "st_user_access";

        /// <summary>
        /// Lists the companies of the group and whether an account of the head company may enter them.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// For a session in the head company only. Needs the <c>Update</c> permission on the form, and the account must be in
        /// the caller's record scope for it. It returns the enabled companies, and a disabled one while the account still has
        /// a grant to it, so that the grant can be deleted. A grant to a company that is no longer in the tenant is returned for the
        /// same reason, with the id for a name. Nothing else about a company is returned, not even the roles the
        /// account holds there.
        /// </remarks>
        /// <exception cref="ForbiddenException">Thrown when the caller may not update accounts.</exception>
        /// <exception cref="UserMessageException">
        /// Thrown when the deployment supports no grants, the caller is not in the head company, or the head company does not
        /// maintain the account.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encoded, ApiAccessRequirement.Authenticated)]
        public virtual GetCompanyAccessResult GetCompanyAccess(GetCompanyAccessArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            Authorize(PermissionActions.Update);
            var company = RequireHeadCompany();
            var account = RequireMaintainedInScope(company, args.RowId);

            var grants = Grants.ListGrants(company.CompanyId, account.RowId)
                .ToDictionary(grant => grant.CompanyId, StringComparer.OrdinalIgnoreCase);
            var group = GroupCompanies(company);
            // Only the id: the company is another tenant's by now, and the account does not get in.
            var outside = grants.Values.Where(grant => !group.Any(item => string.Equals(item.CompanyId, grant.CompanyId, StringComparison.OrdinalIgnoreCase)))
                .Select(grant => new AccountCompanyAccess { CompanyId = grant.CompanyId, CompanyName = grant.CompanyId, Granted = true });
            var companies = group
                .Where(item => item.Enabled || grants.ContainsKey(item.CompanyId))
                .Select(item =>
                {
                    bool isHead = item.IsHeadCompany;
                    var grant = grants.GetValueOrDefault(item.CompanyId);
                    return new AccountCompanyAccess
                    {
                        CompanyId = item.CompanyId,
                        CompanyName = item.CompanyName,
                        IsHeadCompany = isHead,
                        Granted = isHead || grant is not null,
                        Enabled = isHead || grant is { Enabled: true },
                    };
                })
                .OrderByDescending(item => item.IsHeadCompany);
            return new GetCompanyAccessResult { Companies = [.. companies, .. outside] };
        }

        /// <summary>
        /// Lets an account of the head company into other companies of the group and shuts it out of others.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// For a session in the head company only, and only for an account the head company owns. Needs the <c>Update</c>
        /// permission on the form, and the account must be in the caller's record scope for it.
        /// <para>
        /// A company that already has a grant is left as it is: one the company turned off stays off. Shutting the account out
        /// deletes the grant and the account's roles in that company and ends its sessions there, on every server; the
        /// company's other data about the person stays. All changes are stored together or not at all.
        /// </para>
        /// <para>
        /// The change is stored before the sessions end. When ending them fails, the call reports the error although the
        /// change already holds; calling it again ends them.
        /// </para>
        /// <para>
        /// In a company whose data is in another database than the head company's, the roles are deleted last. When that fails
        /// the call reports it: the account is shut out all the same, and the roles left there are deleted by calling again or
        /// before the account is let in the next time.
        /// </para>
        /// </remarks>
        /// <exception cref="ForbiddenException">Thrown when the caller may not update accounts.</exception>
        /// <exception cref="UserMessageException">
        /// Thrown when the deployment supports no grants, the caller is not in the head company, the head company does not
        /// maintain the account, a company to add does not exist or is disabled, a company to add already has an account with
        /// the same login id, the account was shut out of a company whose roles could not be deleted, or the group changed while
        /// the account was being let in.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encoded, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SetCompanyAccessResult SetCompanyAccess(SetCompanyAccessArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            Authorize(PermissionActions.Update);
            var company = RequireHeadCompany();
            var account = RequireMaintainedInScope(company, args.RowId);

            string[] added = NormalizeIds(args.AddedCompanyIds);
            string[] removed = NormalizeIds(args.RemovedCompanyIds);
            // A disabled company takes no new grant and can still lose one.
            var others = GroupCompanies(company).Where(item => !item.IsHeadCompany)
                .ToDictionary(item => item.CompanyId, StringComparer.OrdinalIgnoreCase);
            // So can one that left the tenant, or no longer exists.
            string[] outside = [.. removed.Where(id => !others.ContainsKey(id))];
            if (outside.Length > 0)
            {
                var granted = Grants.ListGrants(company.CompanyId, account.RowId).Select(grant => grant.CompanyId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var stored = Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyRepository>().GetCompanySummaries()
                    .ToDictionary(item => item.CompanyId, StringComparer.OrdinalIgnoreCase);
                foreach (string id in outside.Where(granted.Contains))
                    others[id] = stored.GetValueOrDefault(id) ?? new CompanySummary { CompanyId = id, CompanyDatabaseId = company.CompanyDatabaseId };
            }
            string? refused = added.FirstOrDefault(id => others.GetValueOrDefault(id) is not { Enabled: true } || removed.Contains(id, StringComparer.OrdinalIgnoreCase))
                ?? removed.FirstOrDefault(id => !others.ContainsKey(id));
            if (refused is not null)
            {
                throw new UserMessageException(PolhemMessages.UserGrantCompanyUnknown,
                    "The company '{0}' does not exist or is disabled.", refused);
            }

            CompanyDatabase[] WithDatabase(string[] ids) => [.. ids.Select(id => new CompanyDatabase(id, others[id].CompanyDatabaseId))];
            var change = Grants.ChangeGrants(company.CompanyId, account.RowId, WithDatabase(added), WithDatabase(removed));
            if (!change.AccountFound) { throw NotMaintained(); }
            if (change.ConflictingCompanies.Count > 0)
            {
                throw new UserMessageException(PolhemMessages.UserGrantIdTaken,
                    "The company '{0}' already has an account with the login id '{1}', so this one cannot be let into it.",
                    string.Join(", ", change.ConflictingCompanies), account.UserId);
            }

            foreach (string companyId in change.Added) { AuditAccess(UserActions.SetCompanyAccess, account, SysFields.CompanyId, string.Empty, companyId); }
            foreach (string companyId in change.Removed) { AuditAccess(UserActions.SetCompanyAccess, account, SysFields.CompanyId, companyId, string.Empty); }
            var logger = Services.GetService<ILogger<UserBusinessObject>>();
            foreach (string companyId in change.Added.Concat(change.TakenBack).Concat(removed))
                PermissionFormSupport.InvalidatePermissions(Services, AccessToken, companyId, logger);
            foreach (string companyId in removed.Concat(change.TakenBack))
                EndSessionsIn(companyId, account.RowId);
            DeleteRolesOf(account, change.RolesToDelete, logger);
            // Last, so that everything the deleted grants call for has happened.
            if (change.TakenBack.Count > 0)
            {
                throw new UserMessageException(PolhemMessages.UserGrantTakenBack,
                    "The account was not let into the company '{0}', because the group changed meanwhile or could not be asked. Reload and try again.",
                    string.Join(", ", change.TakenBack));
            }
            return new SetCompanyAccessResult();
        }

        private void DeleteRolesOf(CompanyUserRow account, IReadOnlyList<CompanyDatabase> companies, ILogger? logger)
        {
            var failed = new List<string>();
            foreach (var item in companies)
            {
                try
                {
                    Grants.DeleteRoles(item, account.RowId);
                }
                catch (Exception ex)
                {
                    // Boundary: the grant is deleted and the sessions have ended, so the other companies are still dealt with
                    // and the caller is told below, whatever went wrong in this one's database.
                    logger?.LogError(ex, "The roles of the account {UserRowId} in the company '{CompanyId}' could not be deleted after its access.",
                        account.RowId, item.CompanyId);
                    failed.Add(item.CompanyId);
                    continue;
                }
                PermissionFormSupport.InvalidatePermissions(Services, AccessToken, item.CompanyId, logger);
            }
            if (failed.Count > 0)
            {
                throw new UserMessageException(PolhemMessages.UserGrantRolesLeft,
                    "The account '{1}' no longer has access to the company '{0}', but its roles there could not be deleted. They give no " +
                    "access and are deleted before the account is let in again.", string.Join(", ", failed), account.UserId);
            }
        }

        /// <summary>
        /// Lists the head company's accounts that were granted access to the caller's company, with their roles there.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// For a session in a company of the group other than the head company. Needs the <c>Read</c> permission on the form.
        /// The accounts are outside every record scope but the unrestricted one, so a caller with a narrower scope gets none.
        /// </remarks>
        /// <exception cref="ForbiddenException">Thrown when the caller may not read accounts.</exception>
        /// <exception cref="UserMessageException">
        /// Thrown when the deployment supports no grants, or the caller is in the head company.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encoded, ApiAccessRequirement.Authenticated)]
        public virtual GetGroupAccountsResult GetGroupAccounts(GetGroupAccountsArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            Authorize(PermissionActions.Read);
            var company = RequireOtherCompany();
            if (ResolveScopeFilter(PermissionActions.Read) is not null) { return new GetGroupAccountsResult(); }

            return new GetGroupAccountsResult
            {
                Accounts = [.. Grants.ListGroupAccounts(company.CompanyDatabaseId, company.CompanyId).Select(row => new GroupAccountSummary
                {
                    RowId = row.Account.RowId,
                    UserId = row.Account.UserId,
                    UserName = row.Account.UserName,
                    RoleNames = [.. row.RoleNames],
                    AccountEnabled = row.Account.Enabled,
                    Enabled = row.GrantEnabled,
                })],
            };
        }

        /// <summary>
        /// Turns the access of a head-company account to the caller's company on or off.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// For a session in a company of the group other than the head company, and only for that company. Needs the
        /// <c>Update</c> permission on the form with an unrestricted record scope. It neither adds nor deletes a grant.
        /// Turning the access off ends the account's sessions in the company, on every server, and leaves its roles for when
        /// it is turned on again. When ending the sessions fails, calling it again ends them.
        /// </remarks>
        /// <exception cref="ForbiddenException">Thrown when the caller may not update accounts.</exception>
        /// <exception cref="UserMessageException">
        /// Thrown when the deployment supports no grants, the caller is in the head company or names their own account, or the
        /// account was not granted to the company.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encoded, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SetGroupAccountEnabledResult SetGroupAccountEnabled(SetGroupAccountEnabledArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            Authorize(PermissionActions.Update);
            var company = RequireOtherCompany();
            var row = ResolveScopeFilter(PermissionActions.Update) is null
                ? Grants.ListGroupAccounts(company.CompanyDatabaseId, company.CompanyId).FirstOrDefault(item => item.Account.RowId == args.RowId)
                : null;
            if (row is null) { throw GrantNotFound(); }
            if (row.Account.RowId == CompanyScope.UserRowId)
            {
                // IMPORTANT: refused in both directions. A server keeps accepting an ended session until it reads the
                // notification, and in that time the account could undo the change that ended it. The caller's own access is
                // on in every other case, so there is nothing to turn on.
                throw args.Enabled ? GrantNotFound()
                    : new UserMessageException(PolhemMessages.UserDisablesSelf, "You cannot disable your own account.");
            }

            if (!Grants.SetGrantEnabled(company.CompanyId, row.Account.RowId, args.Enabled)) { throw GrantNotFound(); }
            if (row.GrantEnabled != args.Enabled)
                AuditAccess(UserActions.SetGroupAccountEnabled, row.Account, EnabledField, row.GrantEnabled, args.Enabled);
            // Also when the grant was off already, so that a call whose sessions did not end can be repeated.
            if (!args.Enabled) { EndSessionsIn(company.CompanyId, row.Account.RowId); }
            return new SetGroupAccountEnabledResult();
        }

        /// <inheritdoc/>
        /// <remarks>
        /// In a company the group's head company let accounts into, those accounts follow the ones the company owns, so that
        /// an employee can be linked to one. An account whose access the company turned off is not offered. Of the lookup
        /// fields they fill the login id, the name and the enabled state; the rest stays empty.
        /// <para>
        /// They are left out for a caller whose record scope is restricted, and when <see cref="FormBusinessObject.GetLookupFilter"/>
        /// returns a filter, which is written for the form's own rows. A subclass that wants both overrides
        /// <see cref="FormBusinessObject.GetLookup"/> and <see cref="ResolveRelationRow"/>.
        /// </para>
        /// </remarks>
        private protected override GetLookupResult ReadLookup(GetLookupArgs args)
        {
            var granted = PickableGroupAccounts()
                .Where(account => StringUtilities.IsEmpty(args.SearchText)
                    || account.UserId.Contains(args.SearchText, StringComparison.OrdinalIgnoreCase)
                    || account.UserName.Contains(args.SearchText, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (granted.Count == 0) { return base.ReadLookup(args); }

            // The owned rows are counted to know on which page the granted ones start.
            bool countAsked = args.Paging?.IncludeTotalCount == true;
            var result = base.ReadLookup(new GetLookupArgs
            {
                SearchText = args.SearchText,
                Paging = new PagingOptions
                {
                    Page = args.Paging?.Page ?? 1,
                    PageSize = args.Paging?.PageSize ?? DefaultLookupPageSize,
                    IncludeTotalCount = true,
                },
            });
            if (result is not { Table: { } table, Paging: { TotalCount: { } owned } paging }) { return result; }

            long pageStart = (long)(paging.Page - 1) * paging.PageSize;
            long skip = Math.Max(0, pageStart - owned);
            foreach (var account in granted.Skip((int)Math.Min(skip, int.MaxValue)).Take(paging.PageSize - table.Rows.Count))
                AddAccountRow(table, account);
            table.AcceptChanges();
            result.Paging = new PagingInfo
            {
                Page = paging.Page,
                PageSize = paging.PageSize,
                TotalCount = countAsked ? owned + granted.Count : null,
                HasMore = pageStart + paging.PageSize < (long)owned + granted.Count,
            };
            return result;
        }

        /// <inheritdoc/>
        /// <remarks>Finds the accounts <see cref="FormBusinessObject.GetLookup"/> offers, the granted ones included.</remarks>
        protected internal override DataRow? ResolveRelationRow(Guid rowId, IEnumerable<string> fieldNames)
        {
            ArgumentNullException.ThrowIfNull(fieldNames);
            var names = fieldNames.ToList();
            if (base.ResolveRelationRow(rowId, names) is { } owned) { return owned; }
            if (PickableGroupAccounts().FirstOrDefault(account => account.RowId == rowId) is not { } granted) { return null; }

            var table = new DataTable(ProgId) { Locale = global::System.Globalization.CultureInfo.InvariantCulture };
            table.Columns.Add(SysFields.RowId, typeof(Guid));
            var fields = DefineAccess.GetFormSchema(ProgId).MasterTable?.Fields;
            foreach (string name in names.Where(name => fields?.Contains(name) == true && !table.Columns.Contains(name)))
                table.Columns.Add(name, StringUtilities.IsEquals(name, EnabledField) ? typeof(bool) : typeof(string));
            AddAccountRow(table, granted);
            return table.Rows[0];
        }

        // The accounts granted to the caller's company that a lookup may offer.
        private IReadOnlyList<CompanyUserRow> PickableGroupAccounts()
        {
            string? companyId = CompanyScope.CompanyId;
            if (string.IsNullOrEmpty(companyId)
                || Services.GetService<ICompanyInfoService>()?.Get(companyId) is not { IsInGroup: true, IsHeadCompany: false } company
                || GetLookupFilter() is not null)
            {
                return [];
            }
            if (LookupAppliesRecordScope && ResolveScopeFilter(PermissionActions.Read) is not null) { return []; }
            return [.. Grants.ListGroupAccounts(company.CompanyDatabaseId, company.CompanyId).Where(row => row.GrantEnabled).Select(row => row.Account)];
        }

        private static void AddAccountRow(DataTable table, CompanyUserRow account)
        {
            var row = table.NewRow();
            foreach (DataColumn column in table.Columns)
            {
                object? value = column.ColumnName.ToLowerInvariant() switch
                {
                    SysFields.RowId => account.RowId,
                    SysFields.Id => account.UserId,
                    SysFields.Name => account.UserName,
                    EnabledField => account.Enabled,
                    _ => null,
                };
                row[column] = value switch
                {
                    null => column.DataType == typeof(string) ? string.Empty : DBNull.Value,
                    Guid rowId when column.DataType == typeof(string) => rowId.ToString(),
                    _ => value,
                };
            }
            table.Rows.Add(row);
        }

        // An empty id stays in the list, where the caller refuses it.
        private static string[] NormalizeIds(string[]? companyIds)
            => [.. (companyIds ?? []).Select(id => CompanyInfo.NormalizeId((id ?? string.Empty).Trim())).Distinct(StringComparer.OrdinalIgnoreCase)];

        private CompanyUserRow RequireMaintainedInScope(CompanyInfo company, Guid rowId)
            => (CreateDataFormRepository(ProgId).ExistsInScope(rowId, ResolveScopeFilter(PermissionActions.Update))
                ? FindMaintained(company, rowId)
                : null) ?? throw NotMaintained();

        private CompanyInfo RequireHeadCompany()
        {
            var company = RequireCompany();
            RequireGrants(company);
            return company.IsHeadCompany
                ? company
                : throw new UserMessageException(PolhemMessages.UserGrantsHeadOnly,
                    "Only the head company decides which companies an account may enter.");
        }

        private CompanyInfo RequireOtherCompany()
        {
            var company = RequireCompany();
            RequireGrants(company);
            return company.IsHeadCompany
                ? throw new UserMessageException(PolhemMessages.UserGrantsNotForHead,
                    "The head company uses its own accounts; none are granted to it.")
                : company;
        }

        private static void RequireGrants(CompanyInfo company)
        {
            if (!company.IsInGroup)
            {
                throw new UserMessageException(PolhemMessages.UserGrantsUnavailable,
                    "Accounts can be let into other companies only in a company group.");
            }
        }

        // The group is the tenant: the companies of any other must not show here, not even by name.
        private IReadOnlyList<CompanySummary> GroupCompanies(CompanyInfo company)
            => Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyRepository>().GetTenantCompanies(company.CompanyId);

        private void AuditAccess(string action, CompanyUserRow account, string fieldName, object before, object after)
        {
            if (!ChangeAuditEnabled()) { return; }
            string rowKey = account.RowId.ToString();
            WriteAuditBestEffort(action, rowKey, () => WriteChangeAudit(ChangeKind.Update, rowKey,
                AuditDiffGram.ForFieldUpdate(AccessTable, rowKey, fieldName, before, after, [(SysFields.Id, account.UserId)]),
                MasterTableNameOf(DefineAccess.GetFormSchema(ProgId)), ProgId + "." + action));
        }

        private ICompanyUserAccessRepository Grants
            => Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserAccessRepository>();

        private static UserMessageException GrantNotFound()
            => new(PolhemMessages.UserGrantNotFound, "The account was not granted access to this company.");
    }
}
