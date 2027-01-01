namespace Polhem.Definition.Identity
{
    /// <summary>
    /// Reads the external identity providers through the cache.
    /// </summary>
    public interface IIdentityProviderService
    {
        /// <summary>
        /// Gets the providers of a scope, loading them on a cache miss.
        /// </summary>
        /// <param name="scope">The scope, such as <see cref="IdentityProviderSet.OperatorScope"/>.</param>
        /// <returns>The providers; the set is empty when the scope has none.</returns>
        IdentityProviderSet Get(string scope);

        /// <summary>
        /// Removes the providers of a scope from this process's cache, so the next read loads them again.
        /// </summary>
        /// <param name="scope">The scope.</param>
        void Remove(string scope);
    }
}
