namespace Polhem.Db.Dml
{
    /// <summary>
    /// A form command builder that can read the group accounts granted to a company through a join.
    /// </summary>
    /// <remarks>
    /// Internal, for the framework's own form repository: it knows whether the deployment honours grants, which the
    /// builder cannot.
    /// </remarks>
    internal interface IGrantedAccountJoins
    {
        /// <summary>
        /// Gets or sets whether a join to the account table also reads an account of another company that has a grant to
        /// the main row's company; see <see cref="TableJoin.MatchGrantedAccounts"/>.
        /// </summary>
        bool JoinGrantedAccounts { get; set; }
    }
}
