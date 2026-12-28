using Polhem.Core;
using Polhem.Db;
using Polhem.Repository;
using Polhem.Repository.Form;

namespace Polhem.Northwind.Backend.Repositories;

/// <summary>
/// <see cref="IOrderRepository"/> over the company database, extending the framework's
/// schema-driven CRUD with the order's hand-written queries.
/// </summary>
/// <remarks>
/// <para>
/// Deriving from <see cref="DataFormRepository"/> is what keeps the CRUD surface intact: the base
/// builds every statement from <c>Order.FormSchema.xml</c>, and this class only adds what a schema
/// cannot state. It is also the framework's construction contract — the factory rejects a bound
/// type that does not derive from it.
/// </para>
/// <para>
/// The target database is not named here. <see cref="RepositoryBase"/> resolves it from the form
/// schema's <c>CategoryId</c> (<c>company</c> for orders) and the session, so the query below
/// reaches the right company's data without this class knowing how many companies exist. The
/// business object used to run the status and number statements itself against
/// <c>ResolveDatabaseId(DbScope.Common)</c> — a company table read through the common route, which
/// this demo got away with only because both categories map to the same SQLite file.
/// </para>
/// <para>
/// The database is not enough on its own: several companies can share one company database, so each
/// query also names the company with <c>sys_company_id = {@CompanyId}</c>. The base hands out a database
/// access bound to the session's company, which fills that placeholder and refuses a statement that
/// leaves it out, so a query that forgot the company fails the first time it runs.
/// </para>
/// <para>
/// The constructor takes exactly the framework's three parameters. A subclass that needs its own
/// dependencies adds interface-typed ones and the factory injects them from DI, but it must not add
/// a second <c>string</c> or <c>Guid</c> — those are already supplied, leaving nothing to bind a
/// second one to.
/// </para>
/// </remarks>
public sealed class OrderRepository : DataFormRepository, IOrderRepository
{
    /// <summary>
    /// Initializes a new <see cref="OrderRepository"/>.
    /// </summary>
    /// <param name="ctx">The shared repository context.</param>
    /// <param name="accessToken">The current request's access token.</param>
    /// <param name="progId">The program identifier (expected to be "Order").</param>
    public OrderRepository(IRepositoryContext ctx, Guid accessToken, string progId)
        : base(ctx, accessToken, progId)
    {
    }

    /// <inheritdoc/>
    public string GetStoredStatus(Guid rowId)
    {
        if (rowId == Guid.Empty) { return string.Empty; }

        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT status FROM ft_order WHERE sys_rowid = {0} AND sys_company_id = {@CompanyId}", rowId);
        return ValueUtilities.CStr(CreateDbAccess().Execute(spec).Scalar ?? string.Empty);
    }

    /// <inheritdoc/>
    public Guid GetStoredCreator(Guid rowId)
    {
        if (rowId == Guid.Empty) { return Guid.Empty; }

        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT sys_insert_user_rowid FROM ft_order WHERE sys_rowid = {0} AND sys_company_id = {@CompanyId}", rowId);
        return ValueUtilities.CGuid(CreateDbAccess().Execute(spec).Scalar ?? Guid.Empty);
    }

    /// <inheritdoc/>
    public string? GetMaxOrderNumber(string likePrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(likePrefix);

        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT MAX(sys_id) FROM ft_order WHERE sys_id LIKE {0} AND sys_company_id = {@CompanyId}", likePrefix);
        return CreateDbAccess().Execute(spec).Scalar as string;
    }

    /// <inheritdoc/>
    public int? GetUnitsInStock(Guid productRowId)
    {
        if (productRowId == Guid.Empty) { return null; }

        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT units_in_stock FROM ft_product WHERE sys_rowid = {0} AND sys_company_id = {@CompanyId}", productRowId);
        var value = CreateDbAccess().Execute(spec).Scalar;
        return value is null or DBNull ? null : ValueUtilities.CInt(value);
    }
}
