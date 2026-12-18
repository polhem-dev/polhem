# Northwind from Scratch — Complete Code

**English** | [繁體中文](README.zh-TW.md)

The complete code of each chapter of the [Northwind from Scratch](../../docs/en/tutorials/README.md) tutorial. Each folder is the whole application at the end of its chapter, not the changes of that chapter.

| Folder | Chapter |
|--------|---------|
| [`Step01`](Step01/) | [1. The backend and the first form](../../docs/en/tutorials/01-backend-and-first-form.md) |
| [`Step02`](Step02/) | [2. Lookups](../../docs/en/tutorials/02-lookups.md) |
| [`Step03`](Step03/) | [3. Master-detail](../../docs/en/tutorials/03-master-detail.md) |
| [`Step04`](Step04/) | [4. Rules and the first business object](../../docs/en/tutorials/04-rules-and-business-object.md) |
| [`Step05`](Step05/) | [5. Permissions](../../docs/en/tutorials/05-permissions.md) |
| [`Step06`](Step06/) | [6. Languages and company customization](../../docs/en/tutorials/06-languages-and-customization.md) |
| [`Step07`](Step07/), [`Step07.Desktop`](Step07.Desktop/) | [7. One backend, two front ends](../../docs/en/tutorials/07-front-ends.md) |
| [`Step08`](Step08/) | [8. Deployment](../../docs/en/tutorials/08-deployment.md) |

## Run a chapter

From the chapter's folder:

```bash
dotnet run -- db upgrade
dotnet run -- db seed-admin --company northwind --company-name "Northwind Traders"
dotnet run
```

Then open <http://localhost:5180> and sign in to the company `northwind` as `admin`. `seed-admin` asks for the password, or reads it from `POLHEM_ADMIN_PASSWORD`. The first run writes the framework's default definitions into `Define/`, a master key to `Define/Master.key` and the database to `northwind.db`; none of them is committed.

From `Step05` on, a chapter also adds users, roles or a company setting; its chapter lists the commands.

## Build

```bash
dotnet build samples/Tutorial/Tutorial.slnx
```

The chapters reference the Polhem projects under `src/` instead of the packages, so they build against the source the tutorial documents. An application of your own references the packages, as chapter 1 shows. CI builds every chapter.
