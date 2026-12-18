# Northwind from Scratch

[繁體中文](../../zh-TW/tutorials/README.md) · [← Docs Index](../README.md)

> Build a small order-entry application, Northwind, one chapter at a time. Each chapter ends with an application that
> runs, and each adds a few definition files to the one before.

Polhem builds the database tables, the API and the screens of a form from its definitions: XML files that say which
fields the form has, how they are stored and how they are laid out. This series starts from an empty folder and adds
one form after another, so you see what each definition file does and what the framework does with it.

The application is a Blazor Server site on MudBlazor. It runs the backend in its own process, keeps its data in a
SQLite file, and serves the same backend to other clients over JSON-RPC.

## Chapters

| Chapter | You build | You learn |
|---------|-----------|-----------|
| [1. The backend and the first form](01-backend-and-first-form.md) | The site, and the `Category` form | The host, the definition folder, `FormSchema`, `TableSchema`, `FormLayout`, the menu, the database commands, the JSON-RPC endpoint |
| [2. Lookups](02-lookups.md) | `Supplier` and `Product` | Relation fields and field mappings: a product picks its supplier and category, with no code |
| [3. Master-detail](03-master-detail.md) | `Customer` and `Order` with its lines | A form with a detail table, and the grid that edits it |
| [4. Rules and the first business object](04-rules-and-business-object.md) | Amounts, totals and checks on the order, its number and its status | Computed fields and rules in the form schema, a business object and its repository, a field change that asks the server |
| [5. Permissions](05-permissions.md) | A clerk and a read-only account | Permission models, roles and grants, and screens that offer only what a role allows |
| [6. Languages and company customization](06-languages-and-customization.md) | The application in Traditional Chinese, and one company's own words | Language resources for the menu and the forms, option sets, the customization layer |
| [7. One backend, two front ends](07-front-ends.md) | A desktop application beside the site | The site's two front ends, the Avalonia shell as a JSON-RPC client of the same backend |
| [8. Deployment](08-deployment.md) | The site in a container, on PostgreSQL | A container image, the master key from the environment, production database settings outside the image |

## Before you start

- **The .NET SDK 10.0.400 or later.** The Polhem packages need its compiler.
- **A code editor.** Any will do; the chapters only edit files and run `dotnet` commands.
- **curl and jq**, for the steps of chapters 1 and 5 that call the API from a terminal. You can skip those steps.
- **The `sqlite3` command**, which chapter 5 uses to write roles into the database.
- **Docker with Compose**, for chapter 8.

No database server is needed: SQLite is a file the site creates.

## The complete code

The complete code of every chapter is in [`samples/Tutorial`](../../../samples/Tutorial/README.md) in the Polhem
repository, one folder per chapter: `Step01` is the application at the end of chapter 1, and so on. Each folder is a
whole application, not the changes of that chapter, so you can start from any of them or compare it with your own.

The code shown in the chapters is read from those files when this site is built, and the CI of the repository builds
those projects, so a page cannot show code that differs from the project.
