namespace Polhem.Db.Dml
{
    /// <summary>
    /// A form command builder that can read accounts of the group's head company through a join.
    /// </summary>
    /// <remarks>
    /// Internal, for the framework's own form repository: it knows whether the deployment honours grants and where the head
    /// company's accounts are, which the builder cannot. The join shows an account that a row names already and lets nobody in.
    /// </remarks>
    internal interface IGroupAccountJoins
    {
        /// <summary>
        /// Gets or sets which accounts of the head company a join to the account table also reads.
        /// </summary>
        GroupAccountJoin GroupAccounts { get; set; }
    }
}
