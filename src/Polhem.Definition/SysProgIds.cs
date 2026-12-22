namespace Polhem.Definition
{
    /// <summary>
    /// Program ID constants used by the system.
    /// </summary>
    public static class SysProgIds
    {
        /// <summary>
        /// System-level business object.
        /// </summary>
        public const string System = "System";

        /// <summary>
        /// Audit-log business object (read-only queries over the <c>st_log_*</c> audit tables).
        /// Doubles as the permission model id gating audit-trail reads.
        /// </summary>
        public const string AuditLog = "AuditLog";

        /// <summary>
        /// Per-form audit rule maintenance (the <c>st_audit_rule</c> form). Doubles as the
        /// permission model id gating who may change the audit policy.
        /// </summary>
        /// <remarks>
        /// Distinct from <see cref="AuditLog"/>, and the pair is easy to mix up: that one reads
        /// what was recorded, this one decides what gets recorded.
        /// </remarks>
        public const string AuditRule = "AuditRule";

        /// <summary>
        /// Company permission model maintenance (the <c>st_permission_model</c> form and its rule and member
        /// tables). Doubles as the permission model id gating who may change which functions a grant reaches.
        /// </summary>
        public const string PermissionModel = "PermissionModel";

        /// <summary>
        /// Company role maintenance (the <c>st_role</c> form with its grant and user-role tables). Doubles as the
        /// permission model id gating who may decide which users hold which grants.
        /// </summary>
        public const string Role = "Role";

        /// <summary>
        /// Company account maintenance (the <c>st_user</c> form): the accounts the signed-in company owns. Doubles as
        /// the permission model id gating who may create and disable accounts and set their passwords.
        /// </summary>
        public const string User = "User";

        /// <summary>
        /// Employee maintenance (the <c>st_employee</c> form), which links a user to a position in a company. A query
        /// condition on a field related to it offers the signed-in user's own employee.
        /// </summary>
        public const string Employee = "Employee";
    }
}
