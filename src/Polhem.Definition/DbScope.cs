namespace Polhem.Definition
{
    /// <summary>
    /// Identifies which logical database (<see cref="Common"/>, <see cref="Company"/> or <see cref="Log"/>) a repository intends to access.
    /// </summary>
    /// <remarks>
    /// Conceptually decoupled from <c>schema.CategoryId</c>: that string is a schema
    /// attribute serialised to XML, while this enum is the runtime access intent used
    /// by <c>IRepositoryDatabaseRouter</c>.
    /// </remarks>
    public enum DbScope
    {
        /// <summary>
        /// Shared cross-company database (e.g. <c>st_company</c>, <c>st_session</c>).
        /// Resolved to the fixed databaseId <c>"common"</c>; does not require a session.
        /// </summary>
        Common,

        /// <summary>
        /// Per-session company database. Resolved by routing through
        /// <see cref="Polhem.Definition.Identity.SessionInfo.CompanyId"/> to <see cref="Polhem.Definition.Identity.CompanyInfo.CompanyDatabaseId"/>.
        /// </summary>
        Company,

        /// <summary>
        /// Shared cross-company log database. Resolved to the fixed databaseId
        /// <c>"log"</c>; does not require a session, allowing methods that run
        /// before or without a session (Login, CreateSession, Logout) to write audit log entries.
        /// </summary>
        Log,
    }
}
