using Polhem.Core;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// The external identity providers of one scope, disabled ones included, as the cache holds them.
    /// </summary>
    public sealed class IdentityProviderSet : IKeyObject
    {
        /// <summary>
        /// The scope of the deployment operators. It is bracketed, so no tenant id can spell it.
        /// </summary>
        public const string OperatorScope = "[operator]";

        /// <summary>
        /// Initializes a new instance of the <see cref="IdentityProviderSet"/> class.
        /// </summary>
        /// <param name="scope">The scope the providers sign in to.</param>
        /// <param name="providers">The providers, in the order a sign-in page shows them.</param>
        public IdentityProviderSet(string scope, IReadOnlyList<IdentityProviderInfo> providers)
        {
            ArgumentException.ThrowIfNullOrEmpty(scope);
            ArgumentNullException.ThrowIfNull(providers);
            Scope = scope;
            Providers = [.. providers];
        }

        /// <summary>Gets the scope the providers sign in to.</summary>
        public string Scope { get; }

        /// <summary>Gets the providers, in the order a sign-in page shows them.</summary>
        public IReadOnlyList<IdentityProviderInfo> Providers { get; }

        /// <summary>
        /// Finds an enabled provider by its exact id.
        /// </summary>
        /// <param name="providerId">The provider id.</param>
        /// <returns>The provider, or <c>null</c> when no enabled one has the id.</returns>
        public IdentityProviderInfo? FindEnabled(string? providerId)
            => Providers.FirstOrDefault(provider => provider.Enabled
                && string.Equals(provider.ProviderId, providerId, StringComparison.Ordinal));

        /// <summary>Gets the cache key: the scope.</summary>
        public string GetKey() => Scope;
    }
}
