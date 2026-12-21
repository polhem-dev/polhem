using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for the login operation: the session and the company it is bound to.
    /// </summary>
    public sealed class LoginResponse : ApiResponse, ILoginResponse
    {
        /// <summary>
        /// Gets or sets the access token used for authenticating subsequent API calls.
        /// </summary>
        public Guid AccessToken { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the expiration time of the AccessToken in UTC.
        /// </summary>
        public DateTime ExpiredAt { get; set; }

        /// <summary>
        /// Gets or sets the RSA-encrypted session encryption key.
        /// </summary>
        public string ApiEncryptionKey { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user account identifier.
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user display name.
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's IANA time zone id (e.g. Asia/Taipei).
        /// </summary>
        /// <remarks>
        /// Returned so the client can render dates and seed new rows on the user's own day rather
        /// than the device's — a user filing a Taipei leave request from New York must still default
        /// to the Taipei date (ADR-032 D12).
        /// </remarks>
        public string TimeZone { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's culture (e.g. zh-TW, en-US): <c>st_user.culture</c>, or the
        /// deployment's default language when the user has none.
        /// </summary>
        /// <remarks>
        /// Returned so the client renders in the language the account says rather than the
        /// device's; the server resolves its own messages for this session in the same culture.
        /// </remarks>
        public string Culture { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the company the session is bound to.
        /// </summary>
        public CompanyInfo Company { get; set; } = new CompanyInfo();

        /// <summary>
        /// Gets or sets the per-model allowed action mask (capability snapshot) for the session's roles in the
        /// company. The client caches this on <c>ClientInfo</c> and its element capability resolver reads it to
        /// degrade toolbar commands, grid actions, and sensitive fields. A model absent from the map means no
        /// permission.
        /// </summary>
        public Dictionary<string, PermissionActions> Capabilities { get; set; } = [];

        /// <summary>
        /// Gets or sets the actions each function (ProgId) can be used for by the session's roles in the company. A
        /// front end degrades a form's commands from it; a ProgId absent from the map has no action.
        /// </summary>
        public Dictionary<string, PermissionActions> ProgramCapabilities { get; set; } = [];

        /// <summary>
        /// Gets or sets the signed-in account's row id (<c>st_user.sys_rowid</c>).
        /// </summary>
        public Guid UserRowId { get; set; }

        /// <summary>
        /// Gets or sets the row id of the employee linked to the account in the company; <see cref="Guid.Empty"/>
        /// when it has none there.
        /// </summary>
        public Guid EmployeeRowId { get; set; }

        /// <inheritdoc />
        IReadOnlyDictionary<string, PermissionActions> ILoginResponse.Capabilities => Capabilities;

        /// <inheritdoc />
        IReadOnlyDictionary<string, PermissionActions> ILoginResponse.ProgramCapabilities => ProgramCapabilities;
    }
}
