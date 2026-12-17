using Polhem.Core.Security;

namespace Polhem.Definition.Security
{
    /// <summary>
    /// Creates and decodes the Base64 text form in which the built-in providers store a master key.
    /// </summary>
    internal static class MasterKeyText
    {
        /// <summary>
        /// Generates a new master key in its Base64 text form.
        /// </summary>
        public static string Generate() => AesCbcHmacKeyGenerator.GenerateBase64CombinedKey();

        /// <summary>
        /// Decodes the Base64 text of a master key.
        /// </summary>
        /// <param name="keyText">The stored text.</param>
        /// <param name="source">Where the text came from, for the error message.</param>
        /// <exception cref="InvalidOperationException">The text is empty or not Base64.</exception>
        public static byte[] Decode(string? keyText, string source)
        {
            if (string.IsNullOrWhiteSpace(keyText))
                throw new InvalidOperationException($"The master key in {source} is empty.");

            try
            {
                return Convert.FromBase64String(keyText.Trim());
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException($"The master key in {source} is not valid Base64.", ex);
            }
        }
    }
}
