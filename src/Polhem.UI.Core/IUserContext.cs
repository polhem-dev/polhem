using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.UI.Core
{
    /// <summary>
    /// The signed-in user's context as a front end sees it.
    /// </summary>
    /// <remarks>
    /// A front end with no backend has no context to supply; the views then treat the user as anonymous and
    /// unrestricted. The capabilities degrade the UI only; the backend remains the security boundary.
    /// </remarks>
    public interface IUserContext
    {
        /// <summary>
        /// Gets the signed-in user, or <c>null</c> when nobody is signed in.
        /// </summary>
        UserInfo? User { get; }

        /// <summary>
        /// Gets the user's capabilities per permission model, or <c>null</c> when enforcement is inactive.
        /// </summary>
        IReadOnlyDictionary<string, PermissionActions>? Capabilities { get; }

        /// <summary>
        /// Gets the actions each function (ProgId) can be used for in the signed-in company, or <c>null</c> when
        /// enforcement is inactive. A form's commands are degraded from it; a ProgId absent from a non-null map has no
        /// action.
        /// </summary>
        /// <remarks>
        /// Has a default body, <c>null</c>, so an implementation written before the member existed keeps compiling; its
        /// commands are then not degraded.
        /// </remarks>
        IReadOnlyDictionary<string, PermissionActions>? ProgramCapabilities => null;

        /// <summary>
        /// Gets the company the user signed in to, or <c>null</c> when there is none.
        /// </summary>
        CompanyInfo? Company { get; }

        /// <summary>
        /// Gets the deployment's default language, the last step of the UI text fall-back chain; empty when unknown.
        /// </summary>
        string DefaultLanguage { get; }

        /// <summary>
        /// Gets the row ids that stand for the user in the signed-in company, or <c>null</c> when no one is signed in.
        /// </summary>
        /// <remarks>
        /// Has a default body, <c>null</c>, so an implementation written before the member existed keeps compiling;
        /// a "me" query condition then matches nothing.
        /// </remarks>
        UserIdentity? Identity => null;
    }
}
