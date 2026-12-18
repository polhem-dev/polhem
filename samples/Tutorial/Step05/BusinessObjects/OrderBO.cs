using System.Data;
using System.Globalization;
using Northwind.Repositories;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;

namespace Northwind.BusinessObjects;

/// <summary>
/// The business object of the <c>Order</c> form. The rules that read only the order itself are declared in
/// <c>Order.FormSchema.xml</c>; this class holds the ones that need the database: the order number, the status
/// change and the stock warning.
/// </summary>
// #region class
public sealed class OrderBO : FormBusinessObject
{
    private static readonly string[] s_statuses = ["Draft", "Confirmed", "Shipped"];

    /// <summary>Initializes a new instance. The factory passes these parameters.</summary>
    public OrderBO(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall)
    {
    }

    private IOrderRepository Repository() => CreateFormRepository<IOrderRepository>();
    // #endregion

    // #region before-save
    /// <inheritdoc/>
    protected override void DoBeforeSave(SaveContext context)
    {
        // The declared expressions and rules run first.
        base.DoBeforeSave(context);

        var master = context.DataSet.Tables["Order"]!.Rows.Cast<DataRow>()
            .First(row => row.RowState != DataRowState.Deleted);
        if (master.RowState == DataRowState.Added)
            AssignOrderNumber(master);
        else
            CheckStatusChange(context.DataSet, master);
    }
    // #endregion

    // #region order-number
    private void AssignOrderNumber(DataRow master)
    {
        if (!string.IsNullOrEmpty(ValueUtilities.CStr(master["sys_id"]))) return;

        var month = DateTime.Today.ToString("yyyyMM", CultureInfo.InvariantCulture);
        var last = Repository().GetMaxOrderNumber($"ORD-{month}-%");
        var next = last is null ? 1 : int.Parse(last[^3..], CultureInfo.InvariantCulture) + 1;
        master["sys_id"] = string.Create(CultureInfo.InvariantCulture, $"ORD-{month}-{next:D3}");
    }
    // #endregion

    // #region status
    private void CheckStatusChange(DataSet dataSet, DataRow master)
    {
        var stored = Repository().GetStoredStatus(ValueUtilities.CGuid(master["sys_rowid"]));
        var submitted = ValueUtilities.CStr(master["status"]);
        int from = Array.IndexOf(s_statuses, stored);
        int to = Array.IndexOf(s_statuses, submitted);

        if (to < 0 || (from >= 0 && to != from && to != from + 1))
            throw new UserMessageException($"An order cannot go from '{stored}' to '{submitted}'.");

        bool linesChanged = dataSet.Tables["OrderDetail"]?.Rows.Cast<DataRow>()
            .Any(row => row.RowState != DataRowState.Unchanged) ?? false;
        if (from >= 1 && linesChanged)
            throw new UserMessageException($"The lines of a '{stored}' order cannot change.");
    }
    // #endregion

    // #region value-change
    /// <inheritdoc/>
    public override FieldValueChangeResult FieldValueChange(FieldValueChangeArgs args)
    {
        // The base call fills the product's mappings: its code, its name and its unit price.
        var result = base.FieldValueChange(args);
        if (args.TableName != "OrderDetail" || args.Row is not { Rows.Count: 1 } table) return result;

        // The row holds the line as it was before this change, so the changed field comes from the arguments.
        var line = table.Rows[0];
        var product = ValueUtilities.CGuid(args.FieldName == "product_rowid" ? args.Value : line["product_rowid"]);
        var quantity = ValueUtilities.CInt(args.FieldName == "quantity" ? args.Value : line["quantity"]);
        if (product == Guid.Empty || quantity <= 0) return result;

        if (Repository().GetUnitsInStock(product) is int stock && quantity > stock)
            result.Warnings["quantity"] = $"Only {stock} in stock. The line can still be saved.";
        return result;
    }
    // #endregion
}
