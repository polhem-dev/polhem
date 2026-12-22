using Polhem.Core.Exceptions;
using Polhem.Definition.Language;

namespace Polhem.Business.Security
{
    /// <summary>
    /// The length a new password must have, for company accounts and deployment operators alike.
    /// </summary>
    internal static class PasswordPolicy
    {
        /// <summary>The fewest characters a new password may have.</summary>
        internal const int MinLength = 8;

        /// <summary>
        /// The most characters a password may have. Far above any password a person types; the bound only keeps a caller
        /// from handing the key derivation a value of any size.
        /// </summary>
        internal const int MaxLength = 1024;

        /// <summary>Gets whether a new password has an acceptable length.</summary>
        /// <param name="password">The new password.</param>
        internal static bool IsAcceptable(string? password)
            => password is { Length: >= MinLength and <= MaxLength };

        /// <summary>Refuses a new password of an unacceptable length, with a message for the user.</summary>
        /// <param name="password">The new password. It never appears in the message.</param>
        /// <exception cref="UserMessageException">Thrown when the password is too short or too long.</exception>
        internal static void Require(string? password)
        {
            if (!IsAcceptable(password))
            {
                throw new UserMessageException(PolhemMessages.PasswordLength,
                    "The password must be between {0} and {1} characters long.", MinLength, MaxLength);
            }
        }
    }
}
