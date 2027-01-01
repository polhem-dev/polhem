namespace Polhem.Definition.Security
{
    /// <summary>
    /// Encrypts the secrets the framework keeps in the database with the deployment's configuration encryption key
    /// (<c>ConfigEncryptionKey</c>).
    /// </summary>
    public interface IConfigSecretProtector
    {
        /// <summary>
        /// Gets whether the deployment has a configuration encryption key. Without one no secret can be stored.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// Encrypts a secret.
        /// </summary>
        /// <param name="secret">The secret.</param>
        /// <returns>The encrypted text, which starts with <c>enc:</c>.</returns>
        /// <exception cref="InvalidOperationException">There is no configuration encryption key.</exception>
        string Protect(string secret);

        /// <summary>
        /// Decrypts a secret.
        /// </summary>
        /// <param name="protectedSecret">A text <see cref="Protect"/> returned.</param>
        /// <returns>
        /// The secret, or an empty string when the text was not encrypted with the deployment's key or was changed.
        /// </returns>
        string Unprotect(string protectedSecret);
    }
}
