namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of testing the address of an external identity provider.
    /// </summary>
    public interface ITestIdentityProviderResponse
    {
        /// <summary>
        /// Gets whether the document was read and its issuer matches.
        /// </summary>
        bool Succeeded { get; }

        /// <summary>
        /// Gets what went wrong, in English; empty after a success.
        /// </summary>
        string ErrorMessage { get; }
    }
}
