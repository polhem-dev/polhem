namespace Polhem.Business.Security
{
    /// <summary>
    /// An account <see cref="Polhem.Business.System.SystemBusinessObject.CreateSession"/> may issue a session for.
    /// </summary>
    /// <param name="CompanyId">The company the session signs in to, in any case.</param>
    /// <param name="UserId">The account's login id, exactly as it is stored: the company's own account, or a
    /// group account granted to it.</param>
    public sealed record ServiceSessionAccount(string CompanyId, string UserId);
}
