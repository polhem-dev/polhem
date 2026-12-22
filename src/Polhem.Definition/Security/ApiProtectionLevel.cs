namespace Polhem.Definition.Security
{
    /// <summary>
    /// API access protection level.
    /// </summary>
    /// <remarks>
    /// It is about the transport: an in-process call satisfies every level. Whether the caller must be signed in is
    /// <see cref="ApiAccessRequirement"/>, which an in-process call does not skip.
    /// </remarks>
    public enum ApiProtectionLevel
    {
        /// <summary>
        /// Public: allows any call without enforced encoding (open to third parties).
        /// </summary>
        Public = 0,
        /// <summary>
        /// Encoded: allows remote calls but requires encoding (serialization and compression).
        /// </summary>
        Encoded = 1,
        /// <summary>
        /// Encrypted: allows remote calls but requires encoding and encryption (serialization, compression, and encryption).
        /// </summary>
        Encrypted = 2,
        /// <summary>
        /// Local only: no encoding validation required; suitable for tools and background services.
        /// </summary>
        LocalOnly = 3
    }
}
