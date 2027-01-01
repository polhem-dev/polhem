using System.Security.Cryptography;
using System.Text;
using Polhem.Core.Security;

namespace Polhem.Definition.Security
{
    /// <summary>
    /// The text form of an encrypted setting: <c>enc:</c> and the base64 of the AES-CBC-HMAC ciphertext.
    /// </summary>
    internal static class EncryptedText
    {
        private const string Prefix = "enc:";

        /// <summary>Returns whether the text has the prefix of an encrypted one.</summary>
        /// <param name="text">The text.</param>
        public static bool IsEncrypted(string text) => text.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>Encrypts a text.</summary>
        /// <param name="plain">The text.</param>
        /// <param name="aesKey">The AES key.</param>
        /// <param name="hmacKey">The HMAC key.</param>
        public static string Encrypt(string plain, byte[] aesKey, byte[] hmacKey)
            => Prefix + Convert.ToBase64String(AesCbcHmacCryptor.Encrypt(Encoding.UTF8.GetBytes(plain), aesKey, hmacKey));

        /// <summary>Decrypts a text that <see cref="IsEncrypted"/> accepts; a malformed or tampered one is empty.</summary>
        /// <param name="text">The encrypted text.</param>
        /// <param name="aesKey">The AES key.</param>
        /// <param name="hmacKey">The HMAC key.</param>
        public static string Decrypt(string text, byte[] aesKey, byte[] hmacKey)
        {
            try
            {
                byte[] encrypted = Convert.FromBase64String(text[Prefix.Length..]);
                return Encoding.UTF8.GetString(AesCbcHmacCryptor.Decrypt(encrypted, aesKey, hmacKey));
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException)
            {
                // A malformed or tampered ciphertext (bad base64, HMAC mismatch, invalid length)
                // decrypts to nothing — fail closed. AesCbcHmacCryptor raises CryptographicException
                // on every integrity failure, so unexpected exceptions still propagate.
                return string.Empty;
            }
        }
    }
}
