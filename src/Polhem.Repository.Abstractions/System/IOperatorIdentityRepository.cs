namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Data access interface for the external identities linked to operator accounts (<c>st_operator_identity</c> in the common
    /// database).
    /// </summary>
    /// <remarks>
    /// An identity is its issuer and subject, compared exactly. It is never an email address, which a provider may let its
    /// users change or give to someone else.
    /// </remarks>
    public interface IOperatorIdentityRepository
    {
        /// <summary>
        /// Finds the link of an identity.
        /// </summary>
        /// <param name="issuer">The issuer the token names.</param>
        /// <param name="subject">The subject the token names.</param>
        /// <returns>The link, or <c>null</c> when the identity is linked to nobody.</returns>
        OperatorIdentityRow? Find(string issuer, string subject);

        /// <summary>
        /// Gets the identities linked to an operator account, the oldest first.
        /// </summary>
        /// <param name="operatorRowId">The account's row id.</param>
        IReadOnlyList<OperatorIdentityRow> GetByOperator(Guid operatorRowId);

        /// <summary>
        /// Counts the links to the identities of an issuer.
        /// </summary>
        /// <param name="issuer">The provider address. A slash at its end, or none, makes no difference.</param>
        int CountByIssuer(string issuer);

        /// <summary>
        /// Links an identity to an operator account.
        /// </summary>
        /// <param name="operatorRowId">The account's row id.</param>
        /// <param name="issuer">The issuer the token names.</param>
        /// <param name="subject">The subject the token names.</param>
        /// <param name="displayName">The name to show for the identity.</param>
        /// <returns>
        /// The identity's link: the new one, or the one it already had, which may belong to another account.
        /// </returns>
        OperatorIdentityRow Link(Guid operatorRowId, string issuer, string subject, string displayName);

        /// <summary>
        /// Records a sign-in with a linked identity.
        /// </summary>
        /// <param name="rowId">The link's row id.</param>
        /// <returns><c>false</c> when the link was removed meanwhile.</returns>
        bool RecordLogin(Guid rowId);

        /// <summary>
        /// Removes one link of an operator account.
        /// </summary>
        /// <param name="operatorRowId">The account's row id.</param>
        /// <param name="rowId">The link's row id.</param>
        /// <returns><c>false</c> when the account has no such link.</returns>
        bool Unlink(Guid operatorRowId, Guid rowId);

        /// <summary>
        /// Removes every link of an operator account.
        /// </summary>
        /// <param name="operatorRowId">The account's row id.</param>
        /// <returns>The number of links removed.</returns>
        int UnlinkAll(Guid operatorRowId);
    }
}
