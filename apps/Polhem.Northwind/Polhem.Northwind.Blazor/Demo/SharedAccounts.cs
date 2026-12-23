using System.Data;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Northwind.Backend;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Northwind.Blazor.Demo;

/// <summary>
/// What the demo site keeps from changing: the accounts every visitor signs in with, and the roles that let those
/// accounts work.
/// </summary>
/// <remarks>
/// The site publishes the passwords, so whoever changes one of these takes the site away from every other visitor until
/// the container is created again. The business objects in this folder ask here and refuse, whichever front end or
/// direct call to <c>/api</c> the change comes from. <see cref="SharedAccountBoTypeResolver"/> puts them in place.
/// </remarks>
internal static class SharedAccounts
{
    /// <summary>Whether the row id is that of a seeded account.</summary>
    /// <param name="services">The backend's services.</param>
    /// <param name="scope">The company of the call.</param>
    /// <param name="userRowId">The account's row id.</param>
    /// <remarks>
    /// The stored login id decides, not one the payload claims: <c>UserBusinessObject</c> refuses to change it, and
    /// refuses a second account with the same one.
    /// </remarks>
    public static bool IsAccount(IServiceProvider services, SessionCompanyScope scope, Guid userRowId)
    {
        if (userRowId == Guid.Empty || string.IsNullOrEmpty(scope.CompanyId)) { return false; }
        var company = services.GetRequiredService<ICompanyInfoService>().Get(scope.CompanyId);
        if (company is null) { return false; }
        string userId = services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>()
            .GetUserId(company.CompanyDatabaseId, userRowId);
        return NorthwindSchemaSeeder.AccountIds.Contains(userId, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether the role id is that of a seeded role.</summary>
    /// <param name="roleId">The role id.</param>
    public static bool IsRole(string roleId)
        => NorthwindSchemaSeeder.RoleIds.Contains(roleId.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets every row id a table's rows carry, in either version and in any state.</summary>
    /// <param name="table">The payload table.</param>
    /// <remarks>
    /// A caller controls the state and both versions of a row, so none of them is trusted to say which stored row it
    /// means.
    /// </remarks>
    public static IReadOnlyCollection<Guid> RowIdsOf(DataTable table)
    {
        if (!table.Columns.Contains(SysFields.RowId)) { return []; }
        var rowIds = new HashSet<Guid>();
        foreach (DataRow row in table.Rows)
        {
            foreach (var version in new[] { DataRowVersion.Original, DataRowVersion.Current }.Where(row.HasVersion))
                rowIds.Add(ValueUtilities.CGuid(row[SysFields.RowId, version]));
        }
        rowIds.Remove(Guid.Empty);
        return rowIds;
    }

    /// <summary>The refusal of a change to a seeded account.</summary>
    public static UserMessageException AccountRefused()
        => new("DemoSite.AccountFixed",
            "Every visitor of this demo site shares this account, so it cannot be changed. Add an account of your own to try this.");

    /// <summary>The refusal of a change to a seeded role.</summary>
    public static UserMessageException RoleRefused()
        => new("DemoSite.RoleFixed",
            "The shared accounts of this demo site depend on this role, so it cannot be changed. Add a role of your own to try this.");

    /// <summary>The refusal of a role that lists a seeded account.</summary>
    public static UserMessageException RoleUserRefused()
        => new("DemoSite.RoleUserFixed",
            "The roles of the accounts every visitor of this demo site shares cannot be changed. Add an account of your own to try this.");

    /// <summary>The refusal of a role payload no front end sends.</summary>
    public static UserMessageException RolePayloadRefused()
        => new("DemoSite.RolePayloadInvalid",
            "A save must carry one role, and each value of its grants and users must have the type its field declares.");

    /// <summary>The refusal of a change to the permission models.</summary>
    public static UserMessageException PermissionModelRefused()
        => new("DemoSite.PermissionModelFixed",
            "Permission models apply to every visitor of this demo site, so they are read-only here.");
}
