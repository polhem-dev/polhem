using System.Data;
using System.Globalization;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Exceptions;
using Polhem.Business.Form;
using Polhem.Definition;
using Polhem.Northwind.Backend.Repositories;

namespace Polhem.Northwind.Backend.BusinessObjects;

/// <summary>
/// Application-layer business object for the <c>Order</c> form — the demo's deliberate
/// "pro-code boundary" example. Most of the order's logic is now declarative: the line
/// <c>amount</c> is a computed field (<c>ValueExpression</c>) and the required-field checks are
/// <c>FormRule</c>s in <c>Order.FormSchema.xml</c>. This class overrides <see cref="GetNewData"/>
/// to seed the order date and <see cref="DoBeforeSave"/> only for the rules a per-row expression
/// cannot yet express: the at-least-one-detail aggregate, the master total (a cross-row SUM), the
/// status-transition guard (needs the stored status), order-number generation (needs the
/// database sequence), and the creator (needs the session and the stored creator).
/// </summary>
/// <remarks>
/// Registered for progId <c>Order</c> via <c>Define/ProgramSettings.xml</c>; the framework's
/// <c>ProgramSettingsBoTypeResolver</c> loads this type by its assembly-qualified name. The
/// pure rules live in <see cref="OrderRules"/> and the in-memory DataSet logic in
/// <see cref="OrderDataSet"/> (both unit-tested); the two database queries live in
/// <see cref="IOrderRepository"/>, bound to the same registry entry as this class.
/// <para>
/// That split is the point of the pairing: the same progId names the business object and the
/// repository, so this class states <i>what</i> the rule is and the repository states <i>how</i> the
/// data is read. It also keeps SQL out of the business object, which is what let these queries be
/// routed to the order's own database instead of the one the business object happened to name.
/// </para>
/// </remarks>
public sealed class OrderBO : FormBusinessObject
{
    /// <summary>
    /// Initializes a new instance. The signature mirrors <see cref="FormBusinessObject"/> so the
    /// factory's <c>Activator.CreateInstance</c> can resolve the constructor.
    /// </summary>
    /// <param name="ctx">The per-call context.</param>
    /// <param name="accessToken">The access token.</param>
    /// <param name="progId">The program identifier (expected to be "Order").</param>
    /// <param name="isLocalCall">
    /// Whether the call originates from a local source. Defaults to <see langword="false"/>, matching
    /// <see cref="FormBusinessObject"/>: constructing a business object directly is the one path that
    /// bypasses the API access validator, so it is the path least in need of being trusted by default.
    /// </param>
    public OrderBO(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall)
    {
    }

    /// <inheritdoc/>
    public override GetNewDataResult GetNewData(GetNewDataArgs args)
    {
        var result = base.GetNewData(args);

        // Seed the order date to today; the status default ("Draft") comes from the FormField.
        var master = result.DataSet?.Tables[OrderDataSet.MasterTable];
        if (master is { Rows.Count: > 0 } && master.Columns.Contains("order_date"))
            master.Rows[0]["order_date"] = DateTime.Today;

        return result;
    }

    /// <inheritdoc/>
    protected override void DoBeforeSave(SaveContext context)
    {
        // Declarative rules run first: the line amount and the order total (ValueExpression), and the
        // customer / product / quantity / at-least-one-line checks (FormRule) declared in Order.FormSchema.xml.
        base.DoBeforeSave(context);

        var dataSet = context.DataSet;
        var master = OrderDataSet.MasterRow(dataSet);

        // The rules a definition cannot express, because they read the database, stay in code:
        EnforceStatusRules(dataSet, master);             // needs the stored status from the database
        AssignOrderNumber(master);                       // needs the database number sequence
        StampCreator(master.Table);                      // needs the session, and the stored creator for an edit
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The order line's product and quantity are marked <c>ValueChangeCallback</c> in
    /// <c>Order.FormSchema.xml</c>. The base call handles the product, a relation field: it brings back the
    /// product's code, name and unit price, the price through a lookup-only mapping since the lookup window does not
    /// show it. This override adds what no mapping can: a warning when the line's quantity exceeds the product's
    /// units in stock. It warns rather than refuses, because an order may be taken ahead of a delivery.
    /// </remarks>
    public override FieldValueChangeResult FieldValueChange(FieldValueChangeArgs args)
    {
        var result = base.FieldValueChange(args);
        if (args.TableName == OrderDataSet.DetailTable
            && (args.FieldName == "quantity" || args.FieldName == "product_rowid"))
        {
            WarnWhenShortOfStock(args, result);
        }
        return result;
    }

    // The row in the arguments is the line as the user sees it, before this change's own results are written, so
    // the product comes from the arguments when it is the field that changed.
    private void WarnWhenShortOfStock(FieldValueChangeArgs args, FieldValueChangeResult result)
    {
        if (args.Row is not { Rows.Count: 1 } table) { return; }
        var line = table.Rows[0];
        Guid productRowId = args.FieldName == "product_rowid"
            ? ValueUtilities.CGuid(args.Value)
            : table.Columns.Contains("product_rowid") ? ValueUtilities.CGuid(line["product_rowid"]) : Guid.Empty;
        int quantity = args.FieldName == "quantity"
            ? ValueUtilities.CInt(args.Value)
            : table.Columns.Contains("quantity") ? ValueUtilities.CInt(line["quantity"]) : 0;
        if (productRowId == Guid.Empty || quantity <= 0) { return; }

        int? stock = Repository().GetUnitsInStock(productRowId);
        if (stock is { } units && quantity > units)
            result.Warnings["quantity"] = OrderRules.ShortOfStockMessage(quantity, units);
    }

    /// <summary>
    /// Status-transition guard for an existing order: the move from the stored status to the
    /// submitted one must be valid, and once the stored status is Confirmed the details are
    /// locked. New orders (Added master) bypass this — their initial status is governed only by
    /// the field default.
    /// </summary>
    private void EnforceStatusRules(DataSet dataSet, DataRow master)
    {
        if (master.RowState == DataRowState.Added) { return; }

        var storedStatus = Repository().GetStoredStatus(ValueUtilities.CGuid(master["sys_rowid"]));
        if (string.IsNullOrEmpty(storedStatus)) { return; }

        var newStatus = ValueUtilities.CStr(master["status"]);
        if (!OrderRules.IsValidTransition(storedStatus, newStatus))
            throw new UserMessageException($"Cannot change order status from '{storedStatus}' to '{newStatus}'.");

        if (OrderRules.DetailsLocked(storedStatus) && OrderDataSet.HasDetailEdits(dataSet))
            throw new UserMessageException($"Order details are locked once the order is '{storedStatus}'.");
    }

    /// <summary>
    /// Assigns the order number <c>ORD-yyyyMM-NNN</c> to a new order whose number is still blank.
    /// </summary>
    /// <remarks>
    /// The sequence is derived from the current per-month maximum read just before insert. Under
    /// concurrent inserts two callers could read the same maximum and collide; the unique index on
    /// <c>sys_id</c> would then reject the second. A production system would allocate from a
    /// transactional sequence table — out of scope for the demo (see the plan's framework-feedback
    /// list).
    /// </remarks>
    private void AssignOrderNumber(DataRow master)
    {
        if (master.RowState != DataRowState.Added) { return; }
        if (!string.IsNullOrEmpty(ValueUtilities.CStr(master["sys_id"]))) { return; }

        var yearMonth = DateTime.Today.ToString("yyyyMM", CultureInfo.InvariantCulture);
        var currentMax = Repository().GetMaxOrderNumber($"ORD-{yearMonth}-%");
        master["sys_id"] = OrderRules.NextOrderNumber(yearMonth, currentMax);
    }

    /// <summary>
    /// Writes who created each order in the payload: the signed-in account for a new order, the stored creator for an
    /// existing one.
    /// </summary>
    /// <remarks>
    /// The save writes every column the payload carries, so whatever a caller sent here is replaced, on every row and
    /// not only the one <see cref="OrderDataSet.MasterRow"/> returns. An unchanged row is corrected too: a later step
    /// of the save may still modify it.
    /// </remarks>
    private void StampCreator(DataTable orders)
    {
        // The exact name wins over one of another letter case, both here and when the save binds the column.
        var column = orders.Columns[SysFields.InsertUserRowId]
            ?? orders.Columns.Add(SysFields.InsertUserRowId, typeof(Guid));

        foreach (DataRow row in orders.Rows)
        {
            switch (row.RowState)
            {
                case DataRowState.Added:
                    row[column] = CellValue(column, CompanyScope.UserRowId);
                    break;
                case DataRowState.Modified:
                    var stored = CellValue(column, StoredCreator(row));
                    row.RewriteVersions((candidate, _, value) => candidate == column ? stored : value);
                    break;
                case DataRowState.Unchanged:
                    row[column] = CellValue(column, StoredCreator(row));
                    row.AcceptChanges();
                    break;
            }
        }
    }

    // The original row id is the one the update matches.
    private Guid StoredCreator(DataRow row)
        => Repository().GetStoredCreator(ValueUtilities.CGuid(row[SysFields.RowId, DataRowVersion.Original]));

    // A caller's payload may carry a GUID as text, which the save keeps.
    private static object CellValue(DataColumn column, Guid value)
        => column.DataType == typeof(string) ? value.ToString() : value;

    /// <summary>
    /// Obtains this program's repository by its own interface — no cast, and no database id to
    /// name: the binding comes from the registry and the routing from the form schema's category.
    /// </summary>
    private IOrderRepository Repository() => CreateFormRepository<IOrderRepository>();
}
