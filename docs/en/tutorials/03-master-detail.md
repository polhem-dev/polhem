# Master-Detail: Orders and Their Lines

[繁體中文](../../zh-TW/tutorials/03-master-detail.md)

About 30 minutes · Complete code: [`samples/Tutorial/Step03`](../../../samples/Tutorial/Step03/)

> Add `Customer` and `Order`. An order has a header and any number of lines, each line a product, a quantity and a
> price. One form holds both, the editor shows the lines in a grid, and the order saves as one unit.

You continue with the project of [chapter 2](02-lookups.md). To start here instead, copy `samples/Tutorial/Step02`,
then run its `db upgrade` and `db seed-admin` commands as [chapter 1](01-backend-and-first-form.md) describes.

## 1. Add the customer

`Customer` has the same fields as `Supplier`, so copy the supplier's three files and rename `Supplier` to `Customer`
and `ft_supplier` to `ft_customer` in them. The results are
[`Customer.FormSchema.xml`](../../../samples/Tutorial/Step03/Define/FormSchema/Customer.FormSchema.xml),
[`ft_customer.TableSchema.xml`](../../../samples/Tutorial/Step03/Define/TableSchema/company/ft_customer.TableSchema.xml) and
[`Customer.FormLayout.xml`](../../../samples/Tutorial/Step03/Define/FormLayout/Customer.FormLayout.xml).

## 2. A form with two tables

The forms so far had one `FormTable`. An order has two: the header and the lines. Create
`Define/FormSchema/Order.FormSchema.xml` with the header first:

[Order.FormSchema.xml](../../../samples/Tutorial/Step03/Define/FormSchema/Order.FormSchema.xml#master "snippet")

The header is a form like the ones before: a number, a date and a customer looked up the way chapter 2 looked up a
supplier. The first `FormTable` is the master table, and its `TableName` matches the `ProgId`.

The lines are a second `FormTable` after it:

[Order.FormSchema.xml](../../../samples/Tutorial/Step03/Define/FormSchema/Order.FormSchema.xml#detail "snippet")

- `sys_master_rowid` ties a line to its order: it holds the `sys_rowid` of the header. The editor fills it when you
  add a line, the backend refuses a line whose order is not the one being saved, and it reads the lines of an order
  by it.
- A line looks up a product the same way the header looks up a customer.

The complete file, with the `FormSchema` element around the two tables, is
[`Order.FormSchema.xml`](../../../samples/Tutorial/Step03/Define/FormSchema/Order.FormSchema.xml).

Each table of the form has its own `TableSchema`. The header's,
[`ft_order.TableSchema.xml`](../../../samples/Tutorial/Step03/Define/TableSchema/company/ft_order.TableSchema.xml),
is like the product's. Create the lines' table, `Define/TableSchema/company/ft_order_detail.TableSchema.xml`:

[Define/TableSchema/company/ft_order_detail.TableSchema.xml](../../../samples/Tutorial/Step03/Define/TableSchema/company/ft_order_detail.TableSchema.xml "snippet")

It has no unique code of its own, so its only unique indexes are the two every table has. `fk_{0}_master` makes
reading the lines of one order fast.

## 3. Lay out the lines as a grid

The layout of the header is sections and fields, as before. The lines go in `Details`, after the sections. Create
`Define/FormLayout/Order.FormLayout.xml`:

[Define/FormLayout/Order.FormLayout.xml](../../../samples/Tutorial/Step03/Define/FormLayout/Order.FormLayout.xml "snippet")

A `LayoutGrid` names a detail table of the form, and its `LayoutColumn`s are the columns of the grid, in order. A
column takes the same `ControlType` a field does: the product column is a lookup box, edited in the cell.

## 4. Register and build

Add the three tables to the `company` category of `Define/DbCategorySettings.xml`:

[Define/DbCategorySettings.xml](../../../samples/Tutorial/Step03/Define/DbCategorySettings.xml#company-tables "snippet")

Add the customer to the master data, and the order to a new folder of the menu, in `Define/MenuSettings.xml`:

[Define/MenuSettings.xml](../../../samples/Tutorial/Step03/Define/MenuSettings.xml#menu "snippet")

Register the two forms in `Define/ProgramSettings.xml`, with the actions they offer:

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step03/Define/ProgramSettings.xml#programs "snippet")

Build the tables, let the `Administrator` role use the new forms, and start the site:

```bash
dotnet run -- db upgrade
dotnet run -- db seed-admin --company northwind
dotnet run
```

## 5. Enter an order

Add a customer under **Master Data**. Then open **Transactions** › **Orders** and choose **New**. Enter an order
number, pick the customer, and add a line in the **Order Details** grid: pick a product in the product cell, then
enter a quantity and a price. Add a second line the same way, and save.

The order saves with its lines, in one transaction: if one line is refused, nothing is saved. Open the order again
and the lines are there; delete it and its lines go with it.

## What you have

Five forms in two menu folders, one of them a master-detail form, and still no code: the backend reads and writes the
two tables together because the form schema says they belong together.

Every form so far accepts any value in any field. The next chapter adds rules, such as a quantity that must be
positive and a line amount computed from the price, and the first lines of C#: a business object.
