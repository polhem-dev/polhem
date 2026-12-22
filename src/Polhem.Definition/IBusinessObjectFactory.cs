namespace Polhem.Definition
{
    /// <summary>
    /// Factory for creating business objects. Used by the API layer to create the BO instance that
    /// handles a particular API call, selected by progId through the type registry.
    /// </summary>
    /// <remarks>
    /// Return type is <c>object</c> rather than <c>IBusinessObject</c> to avoid a
    /// reverse dependency from <c>Polhem.Definition</c> to <c>Polhem.Business</c> (where
    /// <c>IBusinessObject</c> lives). The API layer dispatches on the returned object by
    /// reflection; a BO calling another BO casts to the axis interface it needs, for example
    /// through the <c>CreateFormBO</c> and <c>CreateSystemBO</c> extensions in <c>Polhem.Business</c>.
    /// </remarks>
    public interface IBusinessObjectFactory
    {
        /// <summary>
        /// Creates the business object registered for the supplied progId.
        /// </summary>
        /// <param name="accessToken">The access token.</param>
        /// <param name="progId">The program ID.</param>
        /// <param name="isLocalCall">
        /// Indicates whether the call originates from a local source. There is deliberately no
        /// default. Creating a business object directly does not pass through <c>ApiAccessValidator</c>, and a local
        /// one with an empty access token acts as the host itself, so the caller must state which side of that
        /// boundary it is on rather than inherit the permissive value.
        /// </param>
        object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall);

        /// <summary>
        /// Creates the business object registered for the supplied progId, for a call that has already taken its
        /// snapshot of the session's company scope, such as one business object calling another.
        /// </summary>
        /// <param name="accessToken">The access token.</param>
        /// <param name="progId">The program ID.</param>
        /// <param name="isLocalCall">Indicates whether the call originates from a local source.</param>
        /// <param name="companyScope">
        /// The calling request's snapshot. The created business object uses it rather than reading the session
        /// again, so both see the same company (ADR-063).
        /// </param>
        object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall, Identity.SessionCompanyScope companyScope);
    }
}
