using Polhem.Db.Schema.Changes;
using Polhem.Definition.Database;

namespace Polhem.Db.Schema
{
    /// <summary>
    /// An alter command builder of a database that refuses some column changes while an index covers the column.
    /// </summary>
    internal interface IIndexAwareAlterBuilder
    {
        /// <summary>
        /// Gets whether an index over the column has to be dropped before the change and created again after it.
        /// </summary>
        /// <param name="change">The column change.</param>
        /// <param name="index">The index of the database that covers the column.</param>
        bool IsBlockedByIndex(AlterFieldChange change, DbTableIndex index);
    }
}
