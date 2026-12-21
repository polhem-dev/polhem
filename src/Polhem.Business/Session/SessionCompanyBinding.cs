using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Session
{
    /// <summary>
    /// The outcome of binding a session to a company: the company record and the capability
    /// snapshot computed for the session's roles within it.
    /// </summary>
    /// <param name="Company">The company the session was bound to.</param>
    /// <param name="Capabilities">
    /// The per-model allowed action mask for the session's roles in that company.
    /// </param>
    public sealed record SessionCompanyBinding(
        CompanyInfo Company,
        IReadOnlyDictionary<string, PermissionActions> Capabilities)
    {
        /// <summary>Gets the account the session was bound as, read from the company database's <c>st_user</c>.</summary>
        public CompanyUserRow? Account { get; init; }

        /// <summary>Gets the user's row id the binding resolved (<c>st_user.sys_rowid</c>).</summary>
        public Guid UserRowId { get; init; }

        /// <summary>
        /// Gets the row id of the employee linked to the user in the company; <see cref="Guid.Empty"/> when there is none.
        /// </summary>
        public Guid EmployeeRowId { get; init; }

        /// <summary>
        /// Gets the actions each function (ProgId) can be used for by the session's roles in the company, as
        /// <see cref="Polhem.Definition.Settings.ComposedPermissionModels.GetAllowedByProgId"/> computes them. A ProgId
        /// absent from the map has no action.
        /// </summary>
        public IReadOnlyDictionary<string, PermissionActions> ProgramCapabilities { get; init; }
            = new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
    }
}
