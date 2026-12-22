namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// A deployment operator account, read from the common database's <c>st_operator</c>.
    /// </summary>
    public sealed class OperatorRow
    {
        /// <summary>
        /// Initializes a new <see cref="OperatorRow"/>.
        /// </summary>
        /// <param name="rowId">The account's row id (<c>sys_rowid</c>).</param>
        /// <param name="operatorId">The login id (<c>sys_id</c>), unique in the deployment.</param>
        /// <param name="operatorName">The display name (<c>sys_name</c>).</param>
        /// <param name="enabled">Whether the account is enabled.</param>
        /// <param name="sessionStamp">The stamp derived from the stored password hash; empty when none is set.</param>
        public OperatorRow(Guid rowId, string operatorId, string operatorName, bool enabled, string sessionStamp)
        {
            RowId = rowId;
            OperatorId = operatorId;
            OperatorName = operatorName;
            Enabled = enabled;
            SessionStamp = sessionStamp;
        }

        /// <summary>Gets the account's row id (<c>sys_rowid</c>).</summary>
        public Guid RowId { get; }

        /// <summary>Gets the login id (<c>sys_id</c>), unique in the deployment.</summary>
        public string OperatorId { get; }

        /// <summary>Gets the display name (<c>sys_name</c>).</summary>
        public string OperatorName { get; }

        /// <summary>Gets whether the account is enabled.</summary>
        public bool Enabled { get; }

        /// <summary>
        /// Gets the stamp a session of the account must carry, derived from the stored password hash, or an empty string
        /// when no password is set. Every stored password gives a new one, the same password set again included.
        /// </summary>
        public string SessionStamp { get; }
    }
}
