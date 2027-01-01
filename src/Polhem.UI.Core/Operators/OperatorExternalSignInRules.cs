using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// How a front end starts an operator's external sign-in and reads what comes back, which every shell shares.
    /// </summary>
    internal static class OperatorExternalSignInRules
    {
        private const int VerifierBytes = 32;

        /// <summary>Creates the secret of one sign-in. Only whoever has it can use the code that comes back.</summary>
        /// <returns>A random text, safe in an address.</returns>
        public static string CreateVerifier() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(VerifierBytes));

        /// <summary>Builds the address that starts a sign-in.</summary>
        /// <param name="startUrl">The address the server gave.</param>
        /// <param name="providerId">The id of the provider.</param>
        /// <param name="returnUrl">The address the browser comes back to.</param>
        /// <param name="verifier">The secret of this sign-in. Only its hash is in the address.</param>
        /// <returns>The address.</returns>
        public static string BuildStartAddress(string startUrl, string providerId, string returnUrl, string verifier)
        {
            string challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            return $"{startUrl}?provider={Uri.EscapeDataString(providerId)}&return_url={Uri.EscapeDataString(returnUrl)}"
                + $"&code_challenge={challenge}";
        }

        /// <summary>Reads what a sign-in returned to the front end.</summary>
        /// <param name="address">The address the browser came back to.</param>
        /// <param name="code">The one-time code, or <c>null</c> when the sign-in failed.</param>
        /// <returns><see langword="false"/> when the address is not that of a returning sign-in.</returns>
        public static bool TryReadReturn(string address, out string? code)
        {
            code = null;
            string withoutFragment = address.Split('#', 2)[0];
            int start = withoutFragment.IndexOf('?');
            if (start < 0) { return false; }
            bool failed = false;
            foreach (string pair in withoutFragment[(start + 1)..].Split('&'))
            {
                int equals = pair.IndexOf('=');
                if (equals < 0) { continue; }
                string value = Uri.UnescapeDataString(pair[(equals + 1)..]);
                if (pair.AsSpan(0, equals).SequenceEqual("error")) { failed = true; }
                else if (pair.AsSpan(0, equals).SequenceEqual("code") && value.Length > 0) { code = value; }
            }
            bool returned = failed || code is not null;
            if (failed) { code = null; }
            return returned;
        }
    }
}
