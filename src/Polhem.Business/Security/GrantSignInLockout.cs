using Polhem.Definition.Security;

namespace Polhem.Business.Security
{
    /// <summary>
    /// The id under which <see cref="ILoginAttemptTracker"/> counts the wrong passwords of an account's sign-ins to the
    /// companies it was granted to, together, in the account's owner company.
    /// </summary>
    /// <remarks>
    /// Without it every grant would give a guesser another full set of attempts at the one password.
    /// <para>
    /// IMPORTANT: apart from the account's sign-ins to its owner. If they shared a count, wrong passwords sent to one company
    /// would lock the login id in the head company, and the lock message there would tell anyone who asks that the
    /// account exists and which company it may enter.
    /// </para>
    /// </remarks>
    internal static class GrantSignInLockout
    {
        // Longer than `SystemBusinessObject.MaxLoginUserIdLength` lets a login id be by default, so a sign-in does not count
        // under it unless a host raises that limit.
        /// <summary>Gets the id to count under.</summary>
        /// <param name="userRowId">The account's row id.</param>
        internal static string IdOf(Guid userRowId) => "grant-sign-in:" + userRowId.ToString();
    }
}
