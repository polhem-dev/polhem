namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An external identity linked to a deployment operator account (<c>st_operator_identity</c>).
    /// </summary>
    public sealed class OperatorIdentitySummary
    {
        /// <summary>Gets or sets the row id of the link, which unlinks it.</summary>
        public Guid RowId { get; set; }

        /// <summary>Gets or sets the provider's issuer.</summary>
        public string Issuer { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name the provider gave when the identity was linked. It is for display only and identifies
        /// nobody.
        /// </summary>
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>Gets or sets when the identity was linked (UTC).</summary>
        public DateTime LinkedAt { get; set; }

        /// <summary>Gets or sets when the identity last signed in (UTC).</summary>
        public DateTime LastLoginAt { get; set; }
    }
}
