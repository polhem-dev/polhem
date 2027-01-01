using Polhem.Core.Security;

namespace Polhem.Definition.Security
{
    /// <summary>
    /// Default <see cref="IConfigSecretProtector"/>: AES-256-CBC with HMAC-SHA256, in the format the database passwords of the
    /// settings use.
    /// </summary>
    public sealed class ConfigSecretProtector : IConfigSecretProtector
    {
        private readonly byte[] _aesKey = [];
        private readonly byte[] _hmacKey = [];

        /// <summary>
        /// Initializes a new instance of the <see cref="ConfigSecretProtector"/> class.
        /// </summary>
        /// <param name="combinedKey">The 64-byte combined AES and HMAC key; <c>null</c> or empty when none is configured.</param>
        public ConfigSecretProtector(byte[]? combinedKey)
        {
            if (combinedKey is not { Length: > 0 }) { return; }
            AesCbcHmacKeyGenerator.FromCombinedKey(combinedKey, out _aesKey, out _hmacKey);
            IsAvailable = true;
        }

        /// <inheritdoc/>
        public bool IsAvailable { get; }

        /// <inheritdoc/>
        public string Protect(string secret)
        {
            ArgumentNullException.ThrowIfNull(secret);
            if (!IsAvailable)
                throw new InvalidOperationException("The deployment has no configuration encryption key.");
            return EncryptedText.Encrypt(secret, _aesKey, _hmacKey);
        }

        /// <inheritdoc/>
        public string Unprotect(string protectedSecret)
        {
            ArgumentNullException.ThrowIfNull(protectedSecret);
            // A text without the prefix was never written by `Protect`. Returning it would use a secret that someone stored
            // in the clear, so it counts as unreadable.
            return IsAvailable && EncryptedText.IsEncrypted(protectedSecret)
                ? EncryptedText.Decrypt(protectedSecret, _aesKey, _hmacKey)
                : string.Empty;
        }
    }
}
