using Polhem.Definition.Identity;

namespace Polhem.Business.Security
{
    /// <summary>
    /// The part of external sign-in that talks to identity providers and keeps short-lived state between two calls.
    /// </summary>
    /// <remarks>
    /// The framework registers no implementation, and without one external sign-in is off. The package
    /// Polhem.Hosting.ExternalSignIn has one for an ASP.NET Core host.
    /// </remarks>
    public interface IExternalSignInService
    {
        /// <summary>
        /// Gets the absolute address the browser opens to start an operator's sign-in.
        /// </summary>
        string OperatorStartUrl { get; }

        /// <summary>
        /// Gets the absolute address a provider sends the browser back to, which its administrator registers there.
        /// </summary>
        string CallbackUrl { get; }

        /// <summary>
        /// Redeems the one-time code of an operator's external sign-in.
        /// </summary>
        /// <param name="providerId">The id of the provider the sign-in was started with.</param>
        /// <param name="code">The code the callback returned to the front end.</param>
        /// <param name="codeVerifier">The verifier whose challenge started the sign-in.</param>
        /// <param name="cancellationToken">Cancels the lookup.</param>
        /// <returns>
        /// The identity, or <c>null</c> when the code is unknown, used or expired, or belongs to another provider or verifier.
        /// </returns>
        Task<ExternalIdentity?> RedeemOperatorCodeAsync(string providerId, string code, string codeVerifier,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Keeps an identity on the server for a few minutes, until its owner names the account to link it to.
        /// </summary>
        /// <param name="identity">The verified identity.</param>
        /// <param name="codeVerifier">The verifier of the sign-in. Only whoever has it can use the ticket.</param>
        /// <param name="cancellationToken">Cancels the call.</param>
        /// <returns>The ticket, a random value that says nothing about the identity.</returns>
        Task<string> CreateLinkTicketAsync(ExternalIdentity identity, string codeVerifier,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds the identity of a ticket. The ticket stays valid, so a mistyped password does not end it.
        /// </summary>
        /// <param name="ticket">The ticket.</param>
        /// <param name="codeVerifier">The verifier the ticket was created with.</param>
        /// <param name="cancellationToken">Cancels the lookup.</param>
        /// <returns>The identity, or <c>null</c> when the ticket is unknown, used or expired, or has another verifier.</returns>
        Task<ExternalIdentity?> FindLinkTicketAsync(string ticket, string codeVerifier,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Ends a ticket that was used.
        /// </summary>
        /// <param name="ticket">The ticket.</param>
        /// <param name="cancellationToken">Cancels the call.</param>
        Task RemoveLinkTicketAsync(string ticket, CancellationToken cancellationToken = default);

        /// <summary>
        /// Reads the discovery document at an address and checks that it belongs there.
        /// </summary>
        /// <param name="issuer">The provider address, which <see cref="IdentityProviderInfo.IsValidIssuer"/> accepts.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>What is wrong, in English, or an empty string when the provider can be used.</returns>
        Task<string> TestProviderAsync(string issuer, CancellationToken cancellationToken = default);
    }
}
