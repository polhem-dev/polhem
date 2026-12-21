using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for login response data: the session and the company it is bound to.
    /// </summary>
    public interface ILoginResponse
    {
        /// <summary>
        /// Gets the access token used for authenticating subsequent API calls.
        /// </summary>
        Guid AccessToken { get; }

        /// <summary>
        /// Gets the expiration time of the AccessToken in UTC.
        /// </summary>
        DateTime ExpiredAt { get; }

        /// <summary>
        /// Gets the RSA-encrypted session encryption key.
        /// </summary>
        string ApiEncryptionKey { get; }

        /// <summary>
        /// Gets the user account identifier.
        /// </summary>
        string UserId { get; }

        /// <summary>
        /// Gets the user display name.
        /// </summary>
        string UserName { get; }

        /// <summary>
        /// Gets the user's IANA time zone id (e.g. Asia/Taipei), the authority for every date the
        /// client renders or seeds (ADR-032 D12).
        /// </summary>
        string TimeZone { get; }

        /// <summary>
        /// Gets the user's culture (e.g. zh-TW, en-US), the language the client renders in and the
        /// server resolves this session's messages in.
        /// </summary>
        string Culture { get; }

        /// <summary>
        /// Gets the company the session is bound to.
        /// </summary>
        CompanyInfo Company { get; }

        /// <summary>
        /// Gets the per-model allowed action mask (the capability snapshot) for the session's roles in the company.
        /// The client caches this and its element capability resolver reads it to degrade toolbar commands, grid
        /// actions, and sensitive fields. A model absent from the map means no permission.
        /// </summary>
        IReadOnlyDictionary<string, PermissionActions> Capabilities { get; }

        /// <summary>
        /// Gets the actions each function (ProgId) can be used for by the session's roles in the company: what the
        /// function offers, that its permission model can grant, and that the roles hold on the model. A front end
        /// degrades a form's commands from it; a ProgId absent from the map has no action.
        /// </summary>
        IReadOnlyDictionary<string, PermissionActions> ProgramCapabilities { get; }

        /// <summary>
        /// Gets the signed-in account's row id (<c>st_user.sys_rowid</c>), which a front end resolves a "me" query
        /// condition to.
        /// </summary>
        Guid UserRowId { get; }

        /// <summary>
        /// Gets the row id of the employee linked to the account in the company (<c>st_employee.sys_rowid</c>);
        /// <see cref="Guid.Empty"/> when it has none there.
        /// </summary>
        Guid EmployeeRowId { get; }
    }
}
