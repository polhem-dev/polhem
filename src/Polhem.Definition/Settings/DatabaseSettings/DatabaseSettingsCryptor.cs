using Polhem.Core;
using Polhem.Core.Security;
using Polhem.Definition.Security;

namespace Polhem.Definition.Settings
{
    /// <summary>
    /// Encrypts and decrypts <see cref="DatabaseServer.Password"/> and
    /// <see cref="DatabaseItem.Password"/> fields on a <see cref="DatabaseSettings"/>
    /// instance in place. Idempotent: passwords already prefixed with <c>enc:</c>
    /// are skipped on encrypt; passwords without the prefix are left untouched on decrypt.
    /// </summary>
    /// <remarks>
    /// Kept out of the serialization callbacks on <see cref="DatabaseSettings"/> so the DTO does
    /// not reach to process-wide static state during serialization. Callers
    /// (<c>CacheDefineAccess</c> at read/save time) inject the combined key explicitly.
    /// </remarks>
    public static class DatabaseSettingsCryptor
    {
        /// <summary>
        /// Encrypts every plain-text <c>Password</c> in place. No-op when
        /// <paramref name="combinedKey"/> is null or empty.
        /// </summary>
        /// <param name="settings">The database settings to mutate.</param>
        /// <param name="combinedKey">The 64-byte combined AES + HMAC key.</param>
        public static void EncryptInPlace(DatabaseSettings settings, byte[]? combinedKey)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (combinedKey == null || combinedKey.Length == 0) return;

            AesCbcHmacKeyGenerator.FromCombinedKey(combinedKey, out var aesKey, out var hmacKey);

            foreach (var server in settings.Servers!.Where(s => StringUtilities.IsNotEmpty(s.Password) && !EncryptedText.IsEncrypted(s.Password)))
            {
                server.Password = EncryptedText.Encrypt(server.Password, aesKey, hmacKey);
            }

            foreach (var item in settings.Items!.Where(i => StringUtilities.IsNotEmpty(i.Password) && !EncryptedText.IsEncrypted(i.Password)))
            {
                item.Password = EncryptedText.Encrypt(item.Password, aesKey, hmacKey);
            }
        }

        /// <summary>
        /// Decrypts every <c>enc:</c>-prefixed <c>Password</c> in place. No-op when
        /// <paramref name="combinedKey"/> is null or empty. Plain-text passwords are
        /// left unchanged; malformed ciphertext is replaced with the empty string.
        /// </summary>
        /// <param name="settings">The database settings to mutate.</param>
        /// <param name="combinedKey">The 64-byte combined AES + HMAC key.</param>
        public static void DecryptInPlace(DatabaseSettings settings, byte[]? combinedKey)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (combinedKey == null || combinedKey.Length == 0) return;

            AesCbcHmacKeyGenerator.FromCombinedKey(combinedKey, out var aesKey, out var hmacKey);

            foreach (var server in settings.Servers!)
                server.Password = Decrypt(server.Password, aesKey, hmacKey);

            foreach (var item in settings.Items!)
                item.Password = Decrypt(item.Password, aesKey, hmacKey);
        }

        /// <summary>
        /// Determines whether any server or item in <paramref name="settings"/> carries a password,
        /// in either plain or <c>enc:</c> form.
        /// </summary>
        /// <param name="settings">The database settings to inspect.</param>
        /// <returns><c>true</c> when at least one <c>Password</c> is non-empty.</returns>
        /// <remarks>
        /// Callers use it to warn when passwords exist but no configuration encryption key is set:
        /// <see cref="EncryptInPlace"/> and <see cref="DecryptInPlace"/> are then silent no-ops, so plain
        /// passwords are saved in the clear and <c>enc:</c> values are never decrypted.
        /// </remarks>
        public static bool HasPasswords(DatabaseSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return (settings.Servers?.Any(s => StringUtilities.IsNotEmpty(s.Password)) ?? false)
                || (settings.Items?.Any(i => StringUtilities.IsNotEmpty(i.Password)) ?? false);
        }

        private static string Decrypt(string password, byte[] aesKey, byte[] hmacKey)
            => StringUtilities.IsEmpty(password) || !EncryptedText.IsEncrypted(password)
                ? password
                : EncryptedText.Decrypt(password, aesKey, hmacKey);
    }
}
