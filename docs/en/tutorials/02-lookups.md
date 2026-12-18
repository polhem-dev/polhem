# Lookups: Products, Suppliers and Categories

[繁體中文](../../zh-TW/tutorials/02-lookups.md)

About 20 minutes · Complete code: [`samples/Tutorial/Step02`](../../../samples/Tutorial/Step02/)

> Add `Supplier` and `Product`. A product refers to its supplier and its category: the editor looks them up in a
> window, the list shows their names, and none of it needs code.

You continue with the project of [chapter 1](01-backend-and-first-form.md). To start here instead, copy
`samples/Tutorial/Step01`, then run its `db upgrade` and `db seed-admin` commands as chapter 1 describes.

## 1. Add the supplier

`Supplier` is a form like `Category`, with more fields. Create its three files with these fields in
`Define/FormSchema/Supplier.FormSchema.xml`:

[Define/FormSchema/Supplier.FormSchema.xml](../../../samples/Tutorial/Step02/Define/FormSchema/Supplier.FormSchema.xml#fields "snippet")

The complete files are in the chapter's code:
[`Supplier.FormSchema.xml`](../../../samples/Tutorial/Step02/Define/FormSchema/Supplier.FormSchema.xml),
[`ft_supplier.TableSchema.xml`](../../../samples/Tutorial/Step02/Define/TableSchema/company/ft_supplier.TableSchema.xml) and
[`Supplier.FormLayout.xml`](../../../samples/Tutorial/Step02/Define/FormLayout/Supplier.FormLayout.xml). The table
has a column for each field of the form, plus `sys_company_id`, as `ft_category` has.

## 2. Add the product and its relations

A product stores which supplier and which category it belongs to. Create
`Define/FormSchema/Product.FormSchema.xml`:

[Define/FormSchema/Product.FormSchema.xml](../../../samples/Tutorial/Step02/Define/FormSchema/Product.FormSchema.xml "snippet")

Look at the supplier, one of the two relations:

[Product.FormSchema.xml](../../../samples/Tutorial/Step02/Define/FormSchema/Product.FormSchema.xml#supplier "snippet")

- `supplier_rowid` holds the `sys_rowid` of the supplier. `RelationProgId="Supplier"` says which form it points to.
- Each `FieldMapping` copies a field of the supplier (`SourceField`) into a field of the product
  (`DestinationField`): when the user picks a supplier, `ref_supplier_id` and `ref_supplier_name` take its code and its
  name.
- `Type="RelationField"` marks those two fields as borrowed. They have no column: whenever a product is read, the
  framework joins the supplier and fills them from it. Rename a supplier and every product shows the new name.

`ListFields` lists `ref_supplier_name` and `ref_category_name`, so the list of products shows names, not row ids.

The table stores only the row ids of the relations. Create
`Define/TableSchema/company/ft_product.TableSchema.xml`:

[Define/TableSchema/company/ft_product.TableSchema.xml](../../../samples/Tutorial/Step02/Define/TableSchema/company/ft_product.TableSchema.xml "snippet")

The two `fk_` indexes keep the join fast. They are ordinary indexes, not foreign-key constraints.

## 3. Lay out the lookups

In the layout, a relation field becomes a lookup box. Create `Define/FormLayout/Product.FormLayout.xml` with these
fields:

[Define/FormLayout/Product.FormLayout.xml](../../../samples/Tutorial/Step02/Define/FormLayout/Product.FormLayout.xml#fields "snippet")

`ControlType="ButtonEdit"` draws a box with a search button that opens a lookup window, which lists the columns of
the supplier's `LookupFields`. `DisplayFields` is what the box shows once a supplier is picked: its code and name. The
complete file is
[`Product.FormLayout.xml`](../../../samples/Tutorial/Step02/Define/FormLayout/Product.FormLayout.xml).

## 4. Register and build

Add the two tables to the `company` category of `Define/DbCategorySettings.xml`:

[Define/DbCategorySettings.xml](../../../samples/Tutorial/Step02/Define/DbCategorySettings.xml#company-tables "snippet")

and the two forms to the menu in `Define/MenuSettings.xml`:

[Define/MenuSettings.xml](../../../samples/Tutorial/Step02/Define/MenuSettings.xml#menu "snippet")

Register the two forms in `Define/ProgramSettings.xml`, with the actions they offer:

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step02/Define/ProgramSettings.xml#programs "snippet")

Build the tables, let the `Administrator` role use the new forms, and start the site:

```bash
dotnet run -- db upgrade
dotnet run -- db seed-admin --company northwind
dotnet run
```

## 5. Try it

Sign in and add a supplier. Then open **Products**, choose **New**, and press the search button of **Supplier**: the
lookup window lists the suppliers. Pick one, pick a category the same way, enter a price and save. The list of
products shows the supplier's and the category's names.

Open the supplier again, change its name and save. The product list shows the new name: it was never copied into the
product.

## What you have

Three forms, one of which refers to the other two, and still no code. The lookup windows, the joins and the names in
the list all come from `RelationProgId` and its field mappings.

The next chapter adds a form with lines: an order and the products it contains.
