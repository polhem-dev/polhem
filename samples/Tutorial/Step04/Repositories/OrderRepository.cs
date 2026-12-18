using Polhem.Core;
using Polhem.Db;
using Polhem.Repository;
using Polhem.Repository.Form;

namespace Northwind.Repositories;

/// <summary>
/// <see cref="IOrderRepository"/> over the company database. The base class builds the reads and writes of the form
/// from <c>Order.FormSchema.xml</c>; this class adds the queries a definition cannot state.
/// </summary>
public sealed class OrderRepository : DataFormRepository, IOrderRepository
{
    /// <summary>Initializes a new instance. The factory passes these three parameters.</summary>
    public OrderRepository(IRepositoryContext ctx, Guid accessToken, string progId)
        : base(ctx, accessToken, progId)
    {
    }

    // #region queries
    /// <inheritdoc/>
    public string GetStoredStatus(Guid rowId)
    {
        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT status FROM ft_order WHERE sys_rowid = {0} AND sys_company_id = {@CompanyId}", rowId);
        return ValueUtilities.CStr(CreateDbAccess().Execute(spec).Scalar ?? string.Empty);
    }

    /// <inheritdoc/>
    public string? GetMaxOrderNumber(string likePattern)
    {
        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT MAX(sys_id) FROM ft_order WHERE sys_id LIKE {0} AND sys_company_id = {@CompanyId}", likePattern);
        return CreateDbAccess().Execute(spec).Scalar as string;
    }
    // #endregion

    /// <inheritdoc/>
    public int? GetUnitsInStock(Guid productRowId)
    {
        var spec = new DbCommandSpec(DbCommandKind.Scalar,
            "SELECT units_in_stock FROM ft_product WHERE sys_rowid = {0} AND sys_company_id = {@CompanyId}",
            productRowId);
        var value = CreateDbAccess().Execute(spec).Scalar;
        return value is null or DBNull ? null : ValueUtilities.CInt(value);
    }
}
