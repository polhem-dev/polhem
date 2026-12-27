namespace Polhem.Db.Dml
{
    /// <summary>
    /// Which accounts besides the main row's company's own a join to <c>st_user</c> reads.
    /// </summary>
    internal enum GroupAccountJoin
    {
        /// <summary>None.</summary>
        None,

        /// <summary>
        /// Those with a grant to the company in <c>st_user_access</c> of the same database. A disabled grant counts as well:
        /// the account can no longer enter the company, but its name still says whom a record points to.
        /// </summary>
        Granted,

        /// <summary>
        /// The projections in the database (<c>is_projection</c>), for a company whose head company is in another one. The
        /// grants are over there, so the join does not ask for one, and a projection still shows its name after the grant is
        /// deleted.
        /// </summary>
        Projected,
    }
}
