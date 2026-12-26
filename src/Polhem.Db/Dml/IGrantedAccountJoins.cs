namespace Polhem.Db.Dml
{
    /// <summary>
    /// A form command builder that can read the group accounts granted to a company through a join.
    /// </summary>
    /// <remarks>
    /// Internal, for the framework's own form repository: it knows whether the deployment honours grants, which the
    /// builder cannot. The join asks only for a grant, not whether the head company owns the account, which the writer of
    /// grants ensures; it shows an account that a row names already and lets nobody in.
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
