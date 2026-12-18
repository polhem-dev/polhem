# Rules and the First Business Object

[繁體中文](../../zh-TW/tutorials/04-rules-and-business-object.md)

About 40 minutes · Complete code: [`samples/Tutorial/Step04`](../../../samples/Tutorial/Step04/)

> Give the order its rules. A line computes its amount and the order its total; an order needs a customer and at
> least one line; picking a product fills in its price. Most of it is declared in the form schema. What needs the
> database, the order number, the status and a stock warning, goes in the first C# class of the application: a
> business object.

You continue with the project of [chapter 3](03-master-detail.md). To start here instead, copy
`samples/Tutorial/Step03`, then run its `db upgrade` and `db seed-admin` commands as [chapter 1](01-backend-and-first-form.md) describes.

## 1. Computed fields

A line's amount is its quantity times its price, less the discount. Replace the last fields of the `OrderDetail`
table in `Define/FormSchema/Order.FormSchema.xml`:

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#amount "snippet")

- `ValueExpression` makes `amount` a computed field. The expression names other fields of the same row, and uses a
  subset of C#: [Expressions and Rules](../definitions/expression-rules.md#expression-syntax) lists what it accepts.
- `NumberKind` says what kind of number a field holds, which decides how it is rounded: an `Amount` is rounded to two
  decimals, a `UnitPrice` keeps its full precision.
- `ReadOnly="true"` keeps the user from typing over it.

The order adds up its lines. Add two fields to the end of the `Order` table, after the customer:

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#status-total "snippet")

- `Sum(OrderDetail.amount)` adds up a field of a detail table, named by the `TableName` of its `FormTable`. Each line
  is rounded before it is added, so the total always equals the sum of the amounts the lines show.
- `status` is a drop-down: `ListItems` are its values, and `DefaultValue` is the value of a new order. Section 4 says
  which changes of status are allowed.

A new order should start on today's date. Give `order_date` a default expression:

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#order-date "snippet")

The editor computes these fields as you type, so you see the amounts at once. That is only a preview: when the order
is saved, the backend computes them again from the definition and stores its own result, whatever the client sent.

## 2. Validation rules

A rule is a condition that must hold before the form is saved. Add the rules after the `Tables` of the form schema:

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#rules "snippet")

- When a `Condition` is false, the save stops and the user sees the `Message`.
- A rule without a `TargetTable` checks the order itself. `Count(OrderDetail) > 0` is the order's line count.
- A rule with `TargetTable="OrderDetail"` checks every line on its own.
- In XML, `>` is written `&gt;`.

## 3. Store the new fields

The computed fields and the status are stored with the order. Add the columns to
`Define/TableSchema/company/ft_order.TableSchema.xml`:

[ft_order.TableSchema.xml](../../../samples/Tutorial/Step04/Define/TableSchema/company/ft_order.TableSchema.xml#new-columns "snippet")

and to `Define/TableSchema/company/ft_order_detail.TableSchema.xml`:

[ft_order_detail.TableSchema.xml](../../../samples/Tutorial/Step04/Define/TableSchema/company/ft_order_detail.TableSchema.xml#new-columns "snippet")

Show the status and the total in the editor, after the customer in `Define/FormLayout/Order.FormLayout.xml`:

[Order.FormLayout.xml](../../../samples/Tutorial/Step04/Define/FormLayout/Order.FormLayout.xml#status-total "snippet")

and the amount as the last column of the grid:

[Order.FormLayout.xml](../../../samples/Tutorial/Step04/Define/FormLayout/Order.FormLayout.xml#amount "snippet")

## 4. A business object for what needs the database

Some rules cannot be written as an expression, because they need more than the order in front of them:

- **The order number** continues the numbers already stored: `ORD-202612-001`, then `ORD-202612-002`.
- **The status** may move one step at a time, Draft to Confirmed to Shipped, and the lines of a confirmed order are
  fixed. Whether a change is allowed depends on the status stored before the change, not on the one being saved.

These rules go in a **business object**: the class the backend runs for every call to a form. Every form has one;
until now the framework's own `FormBusinessObject` served them all. The order gets a subclass of it.

### The repository

A business object holds rules, not SQL. The queries go in the form's **repository**, which the framework already
builds for every form to read and write it. Declare the order's own queries in
`Repositories/IOrderRepository.cs`:

[Repositories/IOrderRepository.cs](../../../samples/Tutorial/Step04/Repositories/IOrderRepository.cs#interface "snippet")

and implement them in `Repositories/OrderRepository.cs`:

[Repositories/OrderRepository.cs](../../../samples/Tutorial/Step04/Repositories/OrderRepository.cs#queries "snippet")

- `DataFormRepository` is the framework's repository, built from the form schema. The subclass keeps all of it and
  only adds queries.
- `{0}` is a parameter: `DbCommandSpec` passes the value to the database separately, never inside the SQL text.
- `{@CompanyId}` is the company of the signed-in user. Several companies can share one database, so every query
  names the company, and the framework refuses a query on a company table that leaves it out.
- The database is not named here: the form schema's `CategoryId="company"` decides which database the repository
  opens.

The complete file, with the stock query section 5 uses, is
[`OrderRepository.cs`](../../../samples/Tutorial/Step04/Repositories/OrderRepository.cs).

### The business object

Create `BusinessObjects/OrderBO.cs`. The class starts with its constructor and a way to reach the repository:

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#class "snippet")

The framework creates the business object for each call and passes the constructor these parameters, so keep them
as they are. `CreateFormRepository` returns the repository of this form as its own interface.

`DoBeforeSave` runs before an order is written:

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#before-save "snippet")

`base.DoBeforeSave` comes first: it computes the fields and checks the rules of the form schema. Then a new order
gets its number, and an order that already exists has its status change checked. The `DataSet` holds the order as
it arrives: the `Order` table with its row, the `OrderDetail` table with the lines, each row marked added, modified,
deleted or unchanged.

The number continues the highest one of the month:

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#order-number "snippet")

The status check reads the stored status and compares it with the one being saved:

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#status "snippet")

A `UserMessageException` stops the save, and the user sees its message. Its text reaches the user as it is, so it
says what is wrong in their terms. Any other exception shows as an internal error.

> Why not a rule? A rule reads the order as the client sends it. Anyone who may save an order can send any status,
> so a check that has to hold reads what is stored. [What a Rule Can Trust](../definitions/expression-rules.md#what-a-rule-can-trust)
> explains the difference.

### Register it

The framework finds the business object and the repository of a form in `Define/ProgramSettings.xml`, where each
form is registered. Give the `Order` entry its two classes:

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step04/Define/ProgramSettings.xml#programs "snippet")

- `BusinessObject` and `Repository` are the full type names, then the assembly. The project is `Northwind.csproj`,
  so the assembly is `Northwind`.
- A form without them, such as `Category`, keeps the framework's own classes.
- The form and its actions are the same, so the `Administrator` role needs no new grant.

## 5. Ask the server when a field changes

Picking a product should bring its price into the line. A mapping can copy a field of the product, but the price is
not in the lookup window, so the editor does not have it. It asks the server instead. Change the product field of
the lines:

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#product "snippet")

- `ValueChangeCallback="true"` makes the editor call the business object's `FieldValueChange` when the field
  changes, and write back what it returns.
- For a relation field, the framework's `FieldValueChange` reads the product and returns every mapping, including
  `unit_price`. `LookupOnly="true"` uses that mapping only when a product is picked: an order read back later keeps
  the price stored on its line, not the product's price of the day.

`quantity` has `ValueChangeCallback` too (section 1). The business object uses it to warn when a line orders more
than the stock:

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#value-change "snippet")

A warning is not an error: the editor shows it with the name of the field, and the order can still be saved.

## 6. Try it

Build the new columns and start the site:

```bash
dotnet run -- db upgrade
dotnet run
```

`db upgrade` adds `status` and `total_amount` to `ft_order`, and `amount` to `ft_order_detail`. Orders saved in
chapter 3 keep their rows; their new columns start empty, so give such an order a status the next time you
edit it.

Give a product a unit price and 10 units in stock. Then open **Transactions** › **Orders** and choose **New**:

1. The date is today and the status Draft. Save at once: the order needs a customer.
2. Pick the customer and save again: the order needs a line.
3. Add a line and pick the product. Its price appears in the line.
4. Enter a quantity of 12. The line warns that only 10 are in stock, and the amount and the total follow.
5. Leave the order number empty and save. The list shows the order with a number such as `ORD-202612-001`.
6. Edit the order, set the status to Shipped and save: an order cannot skip Confirmed.

The order and its lines are saved in one database transaction: if writing a line fails, the order is not written
either. Deleting an order deletes its lines.

## What you have

The first two C# classes of the application, beside definitions that still do most of the work. The form schema
holds the rules that read only the order; the business object holds the ones that read the database; the repository
holds the SQL.

`admin` is still the only user, and its `Administrator` role holds every action. The next chapter adds users with
roles of their own: a clerk who enters orders, and an account that may only read them.
