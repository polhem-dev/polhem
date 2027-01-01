namespace Polhem.Definition
{
    /// <summary>
    /// Columns the framework refuses to write, read, filter or sort on through the FormSchema-driven
    /// data path, whatever a deployment's own definitions declare.
    /// </summary>
    /// <remarks>
    /// WARNING: entries here guard privilege, not data shape. The FormSchema path writes whichever
    /// columns a form declares, so a deployment that builds a maintenance form over one of these
    /// tables would otherwise hand its ordinary users a way to grant themselves the column's
    /// privilege. Each protected column has exactly one legitimate write path — a dedicated,
    /// separately gated operation — and this list is what keeps that "exactly one" true.
    /// <para>
    /// Reads are guarded too, because a column that can be filtered or sorted on can be read one
    /// comparison at a time. A query that names a protected column in its select list, filter or
    /// sort is refused, and a query that asks for every field leaves protected columns out. That
    /// includes a relation field whose source is a protected column of the related table.
    /// </para>
    /// </remarks>
    public static class ProtectedFields
    {
        /// <summary>
        /// The password hash on <c>st_user</c> and <c>st_operator</c>. Written only by the dedicated password operations,
        /// which hash what they store.
        /// </summary>
        /// <remarks>
        /// WARNING: this column grants the privilege of <i>being</i> the user, so the FormSchema path
        /// must not write it whatever a deployment's user-maintenance form declares. Its shape is
        /// also load-bearing — <see cref="Polhem.Core.Security.PasswordHasher.VerifyPassword"/> reads the iteration count, salt
        /// and hash out of the stored string — so a form writing it would be storing values the
        /// verifier never produced.
        /// </remarks>
        public const string Password = "password";

        /// <summary>
        /// The mark on an <c>st_user</c> row that is a copy of an account kept in another database. Written only by what
        /// synchronizes the copies; a form that could clear it could take the copied account over.
        /// </summary>
        public const string Projection = "is_projection";

        /// <summary>
        /// The encrypted client secret on <c>st_identity_provider</c>. Written only by the operation that saves a provider,
        /// which encrypts it.
        /// </summary>
        public const string ClientSecret = "client_secret";

        private static readonly HashSet<string> s_protected = new(StringComparer.OrdinalIgnoreCase)
        {
            $"st_user.{Password}",
            $"st_operator.{Password}",
            $"st_user.{Projection}",
            $"st_identity_provider.{ClientSecret}",
            // Whoever could write it would have the stored secret sent to an address of their own.
            "st_identity_provider.issuer",
            // Whoever could write these would link an identity of their own to an operator account.
            "st_operator_identity.operator_rowid",
            "st_operator_identity.identity_key",
        };

        /// <summary>
        /// Determines whether a column may not be written or queried through the FormSchema-driven
        /// data path.
        /// </summary>
        /// <param name="tableName">The database table name.</param>
        /// <param name="fieldName">The column name.</param>
        /// <returns><c>true</c> when the column is protected; otherwise, <c>false</c>.</returns>
        public static bool IsProtected(string tableName, string fieldName)
        {
            if (string.IsNullOrEmpty(tableName) || string.IsNullOrEmpty(fieldName)) { return false; }
            return s_protected.Contains($"{tableName}.{fieldName}");
        }
    }
}
