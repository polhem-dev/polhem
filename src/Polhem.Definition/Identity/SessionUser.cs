using System.Text.Json.Serialization;
using System.ComponentModel;
using System.Xml.Serialization;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// User data stored in session info.
    /// Retains the information needed to reconstruct a <see cref="SessionInfo"/>; this data is persisted in the database.
    /// </summary>
    public sealed class SessionUser
    {
        /// <summary>
        /// Gets or sets the access token.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: excluded from the persisted XML, and from JSON for the same reason. The token is a bearer credential, and the seed
        /// row is found by a hash of it, so the repository restores this property from the token the
        /// request presented after reading the row. A seed written before the exclusion still
        /// deserializes; the stale value it carries is overwritten on read.
        /// </remarks>
        [XmlIgnore, JsonIgnore]
        [Browsable(false)]
        public Guid AccessToken { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the user account ID.
        /// </summary>
        [Category("Session")]
        [Description("User account ID.")]
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user name.
        /// </summary>
        [Category("Session")]
        [Description("User name.")]
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the session expiration time.
        /// </summary>
        [DefaultValue(typeof(DateTime), "0001-01-01T00:00:00.0000000Z")]
        [Category("Session")]
        [Description("Session expiration time.")]
        public DateTime EndTime { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Gets or sets the company the session signed in to, or <c>null</c> in a seed that names none.
        /// </summary>
        /// <remarks>
        /// One of the company-scoped values in the seed, because it cannot be derived: nothing in the database records
        /// which company the user signed in to. Everything else sign-in snapshots onto the session (roles,
        /// customization code, record-scope row ids) is recomputed on rebuild, which is also what keeps a revoked
        /// permission from surviving in a stale snapshot. A session never changes company (ADR-012), so the value is
        /// written once, when the session is created.
        /// </remarks>
        [Category("Session")]
        [Description("Company the session signed in to.")]
        public string? CompanyId { get; set; }

        /// <summary>
        /// Gets or sets the company that owns the account (<c>st_user.sys_company_id</c>).
        /// </summary>
        /// <remarks>
        /// The same as <see cref="CompanyId"/> unless a group account signed in to another company of its group
        /// through a grant. A login id is unique only within its owner company, so the owner company and
        /// <see cref="UserRowId"/> are what name the account.
        /// </remarks>
        [Category("Session")]
        [Description("Company that owns the account.")]
        public string OwnerCompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the account's row id (<c>st_user.sys_rowid</c>).
        /// </summary>
        /// <remarks>
        /// A rebuild reads the account by this row id rather than by <see cref="UserId"/>, and a seed without one does
        /// not rebuild.
        /// </remarks>
        [Category("Session")]
        [Description("Row id of the account.")]
        public Guid UserRowId { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the row id of the operator account (<c>st_operator.sys_rowid</c>) for a deployment operator's
        /// session, or <see cref="Guid.Empty"/> for a company account's.
        /// </summary>
        /// <remarks>
        /// An operator session has no company: its seed carries this row id and no <see cref="CompanyId"/> or
        /// <see cref="UserRowId"/>, and a seed that carries both kinds is not rebuilt (ADR-071 decision 10).
        /// </remarks>
        [Category("Session")]
        [Description("Row id of the operator account.")]
        public Guid OperatorRowId { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the stamp the operator account had at sign-in (<see cref="OperatorInfo.SessionStamp"/>), or an
        /// empty string for a company account's session.
        /// </summary>
        /// <remarks>
        /// A digest derived from the stored password hash, so a seed whose account has since changed its password does
        /// not rebuild. Neither the password nor its hash can be read from it.
        /// </remarks>
        [Category("Session")]
        [Description("Stamp of the operator account at sign-in.")]
        public string OperatorStamp { get; set; } = string.Empty;

        /// <summary>
        /// Returns a string representation of this object.
        /// </summary>
        public override string ToString()
        {
            return $"{UserId} : {UserName}";
        }
    }
}
