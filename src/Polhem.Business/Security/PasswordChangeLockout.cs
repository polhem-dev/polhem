using Polhem.Definition.Security;

namespace Polhem.Business.Security
{
    /// <summary>
    /// The id under which <see cref="ILoginAttemptTracker"/> counts the wrong current passwords of an account's password
    /// changes, apart from its sign-ins.
    /// </summary>
    internal static class PasswordChangeLockout
    {
        // Longer than any login id the account table holds, so it is never the key a sign-in counts under.
        /// <summary>Gets the id to count under.</summary>
        /// <param name="userRowId">The account's row id.</param>
        internal static string IdOf(Guid userRowId) => "password:" + userRowId.ToString();
    }
}
