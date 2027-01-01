using Polhem.Definition.Identity;

namespace Polhem.ObjectCaching.Services
{
    /// <summary>
    /// Reads the external identity providers through <see cref="ICacheContainer.IdentityProvider"/>.
    /// </summary>
    public sealed class IdentityProviderService : IIdentityProviderService
    {
        private readonly ICacheContainer _cache;

        /// <summary>
        /// Initializes a new <see cref="IdentityProviderService"/> backed by the supplied cache container.
        /// </summary>
        /// <param name="cache">The cache container hosting the provider cache.</param>
        public IdentityProviderService(ICacheContainer cache)
        {
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <inheritdoc/>
        public IdentityProviderSet Get(string scope) => _cache.IdentityProvider.Get(scope) ?? new IdentityProviderSet(scope, []);

        /// <inheritdoc/>
        public void Remove(string scope) => _cache.IdentityProvider.Remove(scope);
    }
}
