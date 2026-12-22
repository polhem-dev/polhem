namespace Polhem.Definition.Identity
{
    /// <summary>
    /// Reads the enabled deployment operator accounts through the cache.
    /// </summary>
    public interface IOperatorInfoService
    {
        /// <summary>
        /// Gets the enabled operator account with the given row id, loading it on a cache miss.
        /// </summary>
        /// <param name="rowId">The account's row id (<c>st_operator.sys_rowid</c>).</param>
        /// <returns>The account, or <c>null</c> when no enabled operator has that row id.</returns>
        OperatorInfo? Get(Guid rowId);

        /// <summary>
        /// Removes the account from this process's cache, so the next read loads it again.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        void Remove(Guid rowId);
    }
}
