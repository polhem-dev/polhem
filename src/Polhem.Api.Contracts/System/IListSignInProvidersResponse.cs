using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of listing the providers an operator can sign in with.
    /// </summary>
    public interface IListSignInProvidersResponse
    {
        /// <summary>
        /// Gets the enabled providers, in the order to show them; empty when external sign-in is not set up.
        /// </summary>
        IReadOnlyList<SignInProvider> Providers { get; }

        /// <summary>
        /// Gets the address the browser opens to start a sign-in; empty when external sign-in is not set up.
        /// </summary>
        string StartUrl { get; }
    }
}
