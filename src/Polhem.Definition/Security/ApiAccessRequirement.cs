namespace Polhem.Definition.Security
{
    /// <summary>
    /// API access authentication requirement.
    /// </summary>
    /// <remarks>
    /// It applies to every call made through the API, in process or remote. What an in-process call may skip is the
    /// <see cref="ApiProtectionLevel"/>.
    /// </remarks>
    public enum ApiAccessRequirement
    {
        /// <summary>
        /// No login required (anonymous access).
        /// </summary>
        Anonymous = 0,
        /// <summary>
        /// Login required (AccessToken must be validated).
        /// </summary>
        Authenticated = 1
    }
}
