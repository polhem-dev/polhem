using Polhem.Core;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An enabled deployment operator account (<c>st_operator</c> in the common database), as the cache holds it.
    /// </summary>
    /// <remarks>
    /// Only enabled accounts are cached: a disabled or unknown operator has no instance. An operator session is valid
    /// only while its account has one with the session's own <see cref="SessionStamp"/>, which is what lets disabling an
    /// account, or changing its password, end its sessions on every node (ADR-071 decision 10).
    /// </remarks>
    public sealed class OperatorInfo : IKeyObject
    {
        /// <summary>
        /// The value an operator's entries carry in place of a company: the <c>company_id</c> and
        /// <c>company_name</c> of its log entries, and the company part of its sign-in lockout key.
        /// </summary>
        /// <remarks>
        /// No company can have this id, since <see cref="CompanyInfo.IsValidId"/> accepts lowercase letters and digits
        /// only, so an operator's lockout never shares a key with a company account's.
        /// </remarks>
        public const string CompanyPlaceholder = "*";

        /// <summary>
        /// The longest operator id, in characters: the width of <c>st_operator.sys_id</c>.
        /// </summary>
        public const int OperatorIdMaxLength = 20;

        /// <summary>
        /// The longest operator display name, in characters: the width of <c>st_operator.sys_name</c>.
        /// </summary>
        public const int OperatorNameMaxLength = 50;

        /// <summary>
        /// Initializes a new instance of the <see cref="OperatorInfo"/> class.
        /// </summary>
        /// <param name="rowId">The account's row id (<c>st_operator.sys_rowid</c>).</param>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="operatorName">The operator's display name.</param>
        /// <param name="sessionStamp">The stamp a session of the account must carry.</param>
        public OperatorInfo(Guid rowId, string operatorId, string operatorName, string sessionStamp)
        {
            RowId = rowId;
            OperatorId = operatorId ?? string.Empty;
            OperatorName = operatorName ?? string.Empty;
            SessionStamp = sessionStamp ?? string.Empty;
        }

        /// <summary>Gets the account's row id (<c>st_operator.sys_rowid</c>).</summary>
        public Guid RowId { get; }

        /// <summary>Gets the operator's login id.</summary>
        public string OperatorId { get; }

        /// <summary>Gets the operator's display name.</summary>
        public string OperatorName { get; }

        /// <summary>
        /// Gets the stamp a session of the account must carry (<see cref="SessionInfo.OperatorStamp"/>). It changes with
        /// the account's password, which ends the sessions signed in with the old one.
        /// </summary>
        public string SessionStamp { get; }

        /// <summary>
        /// Gets the cache key: the row id, which is also what an operator session names the account by.
        /// </summary>
        public string GetKey() => RowId.ToString();
    }
}
