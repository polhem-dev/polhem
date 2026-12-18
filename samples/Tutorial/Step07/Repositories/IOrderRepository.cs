using Polhem.Repository.Abstractions.Form;

namespace Northwind.Repositories;

// #region interface
/// <summary>
/// Data access for the <c>Order</c> form: the framework's reads and writes, plus the queries <c>OrderBO</c> needs.
/// </summary>
public interface IOrderRepository : IDataFormRepository
{
    /// <summary>Reads the status stored for an order, or an empty string when it does not exist.</summary>
    string GetStoredStatus(Guid rowId);

    /// <summary>Reads the highest order number that matches a <c>LIKE</c> pattern, or <c>null</c> when none does.</summary>
    string? GetMaxOrderNumber(string likePattern);

    /// <summary>Reads a product's units in stock, or <c>null</c> when the product does not exist.</summary>
    int? GetUnitsInStock(Guid productRowId);
}
// #endregion
