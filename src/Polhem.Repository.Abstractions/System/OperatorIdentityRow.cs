namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// An external identity linked to an operator account, read from the common database's <c>st_operator_identity</c>.
    /// </summary>
    /// <param name="RowId">The link's row id (<c>sys_rowid</c>).</param>
    /// <param name="OperatorRowId">The operator account's row id (<c>st_operator.sys_rowid</c>).</param>
    /// <param name="Issuer">The provider's issuer, as its tokens name it.</param>
    /// <param name="DisplayName">The name the provider gave when the identity was linked; for display only.</param>
    /// <param name="LinkedAt">When the identity was linked (UTC).</param>
    /// <param name="LastLoginAt">When the identity last signed in (UTC).</param>
    public sealed record OperatorIdentityRow(
        Guid RowId, Guid OperatorRowId, string Issuer, string DisplayName, DateTime LinkedAt, DateTime LastLoginAt);
}
