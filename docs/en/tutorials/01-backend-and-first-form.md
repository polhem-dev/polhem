# The Backend and the First Form: Categories

[繁體中文](../../zh-TW/tutorials/01-backend-and-first-form.md)

About 45 minutes · Complete code: [`samples/Tutorial/Step01`](../../../samples/Tutorial/Step01/)

> Create the site that hosts the Polhem backend, give it a SQLite database, and add the first form, `Category`, from
> three definition files. At the end you sign in, enter categories in the browser and read them back over JSON-RPC.

This chapter has two halves. The first sets up the host once: the packages, `Program.cs`, the Blazor shell and the
database. The second adds a form, which is what every later chapter repeats.

## 1. Create the project

Create an empty ASP.NET Core project and add the packages:

```bash
dotnet new web -o Northwind
cd Northwind
dotnet add package Polhem.Hosting
dotnet add package Polhem.Web.Blazor.Server
dotnet add package Polhem.Web.Blazor.Mud
dotnet add package Polhem.JsonRpc.AspNetCore --version 1.4.0
dotnet add package Microsoft.Data.Sqlite
```

| Package | What it brings |
|---------|----------------|
| `Polhem.Hosting` | The backend: definitions, data access, business objects, sessions, and the database commands |
| `Polhem.Web.Blazor.Server` | Runs the Blazor front end against the backend in the same process |
| `Polhem.Web.Blazor.Mud` | The screens, drawn with MudBlazor: sign-in, menu, list, form, lookups |
| `Polhem.JsonRpc.AspNetCore` | The JSON-RPC endpoint, for clients outside this process. The Polhem packages name one exact version of it, so take that one |
| `Microsoft.Data.Sqlite` | The SQLite driver. The framework ships no driver; you add the one for your database |

The project in `samples/Tutorial/Step01` references the Polhem projects of the repository instead of the packages, so
it builds against the source it documents. Everything else in it is what you write here.

Fix the port, so the addresses in this tutorial match. Replace `Properties/launchSettings.json`:

[launchSettings.json](../../../samples/Tutorial/Step01/Properties/launchSettings.json "snippet")

## 2. Write `Program.cs`

Replace `Program.cs`:

[Program.cs](../../../samples/Tutorial/Step01/Program.cs "snippet")

- **The driver.** `DbProviderRegistry` and `DbDialectRegistry` tell the framework how to open a SQLite connection and
  how to write SQLite's SQL. Each database has its own pair; [Getting Started](../getting-started/getting-started.md#3-register-your-database-dialect)
  lists them.
- **`AddPolhemBackend`** is the backend. It reads the definition folder, `Define`, next to the project, and registers
  everything the framework needs.
- **`AddPolhemBlazor` with `UseLocalProvider`** lets the pages call the backend directly, without a network hop.
  **`AddPolhemShell`** adds the sign-in screen, the menu and the form pages; the company and user it names are only
  the values the sign-in screen starts with. **`AddPolhemMud`** draws them with MudBlazor.
- **`AddJsonRpcServer` and `MapJsonRpc("/api")`** publish the same backend at `/api`, for any other client. Section 7
  calls it.
- **`DatabaseCommandLine.TryRun`** makes `dotnet run -- db …` run a database command and exit instead of starting the
  site. Section 4 uses it.

The backend needs a master key, which protects the other keys in its settings. In development it can be a file that
the first run creates. Replace `appsettings.Development.json`:

[appsettings.Development.json](../../../samples/Tutorial/Step01/appsettings.Development.json "snippet")

Outside the Development environment the site reads the key from the `POLHEM_MASTER_KEY` environment variable instead.
Keep `Define/Master.key` out of source control.

## 3. Add the Blazor shell

The pages come from the packages; the site only needs the Blazor entry points. Create these files under
`Components/`:

[Components/App.razor](../../../samples/Tutorial/Step01/Components/App.razor "snippet")

[Components/Routes.razor](../../../samples/Tutorial/Step01/Components/Routes.razor "snippet")

[Components/_Imports.razor](../../../samples/Tutorial/Step01/Components/_Imports.razor "snippet")

[Components/Pages/Home.razor](../../../samples/Tutorial/Step01/Components/Pages/Home.razor "snippet")

[Components/Pages/FormHost.razor](../../../samples/Tutorial/Step01/Components/Pages/FormHost.razor "snippet")

`PolhemShellLayout` shows the sign-in screen until you have signed in, then the menu. One page, `FormHost`, shows
every form: the route names the form, and `FormPage` builds the list and the editor from its definitions.

## 4. Create the database

The framework reads its settings from XML files in the `Define` folder. You write one of them yourself: where the
databases are. Create `Define/DatabaseSettings.xml`:

[Define/DatabaseSettings.xml](../../../samples/Tutorial/Step01/Define/DatabaseSettings.xml "snippet")

The framework spreads its data over three database categories: `common` for sessions and companies,
`company` for accounts and business data, and `log` for the audit trail. A real deployment often gives each its own database;
this one puts all three in one SQLite file. `|DataDirectory|` stands for the folder that holds `Define`, the project
folder, whichever folder you start the site from.

Now build the tables:

```bash
dotnet run -- db upgrade
```

The first run of the backend adds the framework's default definitions that `Define` does not have yet:
`SystemSettings.xml`, `DbCategorySettings.xml`, the `TableSchema` of every framework table, and a few forms of its
own. It never overwrites a file that exists, so the files are yours to change. The command then creates every table
that `DbCategorySettings.xml` lists and prints one line per table.

Create the first user and the company it works in:

```bash
dotnet run -- db seed-admin --company northwind --company-name "Northwind Traders"
```

The command asks for the password of the user `admin`, or reads it from the `POLHEM_ADMIN_PASSWORD` environment
variable. Remember it: you sign in with it in section 6. It also gives `admin` the `Administrator` role, which holds
every action on every form the backend knows about. A user can use a form only through a role, so you run this command
again whenever you add a form, as section 5 does.

Keep `northwind.db` out of source control, like the master key.

## 5. Add the first form

A form is three definition files, all named after the form:

| File | Describes |
|------|-----------|
| `FormSchema` | The fields of the form, and how the list and the lookups show it |
| `TableSchema` | The database table behind it: columns, types, indexes |
| `FormLayout` | How the editor arranges the fields |

### The form schema

Create `Define/FormSchema/Category.FormSchema.xml`:

[Define/FormSchema/Category.FormSchema.xml](../../../samples/Tutorial/Step01/Define/FormSchema/Category.FormSchema.xml "snippet")

- `ProgId` is the name of the form. The menu, the API and the other files refer to it.
- `CategoryId="company"` puts the data in the company database. Business data always goes there; each company sees
  only its own rows.
- `ListFields` are the columns of the list, and `LookupFields` the columns another form shows when it looks up a
  category (chapter 2).
- `FormTable` maps the form to the table `ft_category`. The `ft_` prefix marks a table of the application; the
  framework's own tables start with `st_`.
- The fields starting with `sys_` follow the framework's conventions: `sys_no` is the table's sequence number,
  `sys_rowid` the row's identity, `sys_id` its code and `sys_name` its name. A form that other forms look up needs
  `sys_id` and `sys_name`.

### The table schema

Create `Define/TableSchema/company/ft_category.TableSchema.xml`. The folder name is the database category:

[Define/TableSchema/company/ft_category.TableSchema.xml](../../../samples/Tutorial/Step01/Define/TableSchema/company/ft_category.TableSchema.xml "snippet")

The table has one column the form does not: `sys_company_id`, the company a row belongs to. The framework fills it
and filters on it, so a form never shows it. The unique index on `sys_company_id` and `sys_id` lets each company use
the same codes. `{0}` in an index name stands for the table name.

Register the table in `Define/DbCategorySettings.xml`, which the first run wrote. Add this line to the `Tables` of
the `company` category:

[Define/DbCategorySettings.xml](../../../samples/Tutorial/Step01/Define/DbCategorySettings.xml#company-tables "snippet")

### The layout

Create `Define/FormLayout/Category.FormLayout.xml`:

[Define/FormLayout/Category.FormLayout.xml](../../../samples/Tutorial/Step01/Define/FormLayout/Category.FormLayout.xml "snippet")

A layout has sections, and a section lists its fields in the order the editor shows them. A field the layout leaves
out, such as `sys_rowid`, is still part of the form; it is only not shown.

### Register the form

The backend serves only the forms that `Define/ProgramSettings.xml` registers, which the first run wrote. Add this
line to its `Items`:

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step01/Define/ProgramSettings.xml#programs "snippet")

`Actions` lists what the form offers: here creating, reading, updating and deleting records. A call for any other
action is refused, and so is every call to a form the file does not list. The first time the site starts, it also adds
the framework's own entries (`System`, `AuditLog`, `AuditRule`, `PermissionModel`, `Role`, `User`) to the file and rewrites
it without its comment.

### The menu

Create `Define/MenuSettings.xml`, so the form appears in the menu:

[Define/MenuSettings.xml](../../../samples/Tutorial/Step01/Define/MenuSettings.xml "snippet")

Build the new table:

```bash
dotnet run -- db upgrade
```

Only `company.ft_category` is created; the other tables are already there. Then let the `Administrator` role use
the new form:

```bash
dotnet run -- db seed-admin --company northwind
```

The user, the company and the role exist already, so the command changes none of them and adds the role's grants for
`Category`. It still asks for a password, but does not apply it to the existing user.

## 6. Run the site

```bash
dotnet run
```

Open <http://localhost:5180>. Sign in to the company `northwind` as `admin` with the password from section 4. The
menu shows **Categories**. Choose **New**, enter a code and a name, and save: the list shows the new category. Edit
it, delete it, filter the list by a column. None of it is code you wrote.

## 7. Call the same form over JSON-RPC

The site also serves the backend at `/api`. This script signs in to the company and lists the categories, the
same calls the screens made:

[call-api.sh](../../../samples/Tutorial/Step01/call-api.sh "snippet")

With the site running, run it from the project folder:

```bash
POLHEM_ADMIN_PASSWORD='<your password>' ./call-api.sh
```

It prints each category as a JSON object with the fields of `ListFields`.

Every call carries an `X-Api-Key` header. Until the deployment issues its first API key, any non-empty value passes;
see [API Key Management](../security/api-key-management.md) for issuing one. The calls here send their arguments as
plain JSON; [JSON-RPC Frontend Integration](../api/jsonrpc-frontend-integration.md) describes the format and the
encrypted variants.

## What you have

A site that signs users in and serves one form, in the browser and over JSON-RPC, from one database. The form is
three XML files and three lines of settings.

The next chapter adds forms that refer to each other: a product picks its supplier and its category.
