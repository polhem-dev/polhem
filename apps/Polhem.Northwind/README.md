# Polhem.Northwind

**English** | [繁體中文](README.zh-TW.md)

A demonstration — the classic **Northwind** inventory business case — built on the [Polhem](../../README.md) framework to show how an application is assembled from definitions. It exists to make one argument concrete:

> **A new screen with full create / read / update / delete, list browsing, and cross-table lookups is a few XML definition files — not UI code, not CRUD code, not SQL.**

Master-data forms, master-detail orders with three lookups, framework organization tables, a per-form audit rule editor, and exactly one hand-written business object (the order rules) — everything else is definitions.

## What it demonstrates

- **Definition-driven CRUD** — `FormSchema` is the single source of truth that drives the UI form, the list view, the database table, and the validation surface.
- **Cross-table lookups with zero code** — a relation field plus a field-mapping in XML gives you a pick dialog, the foreign key, and the denormalized display columns (re-derived by a server JOIN on reload).
- **Master-detail documents** — orders carry a detail grid with per-row product lookup, saved and reloaded as one unit.
- **Declared rules, and one business-logic object for the rest** — the order's required fields, at-least-one-line check, per-line amount and order total are declared in its `FormSchema`; order numbering, status transitions, the creator and the stock warning are the *only* C# business logic in the app, in one `OrderBO`. The comparison table below shows exactly which behavior is definition, which is framework, and which is application code.
- **Framework system tables (`st_`) alongside business tables (`ft_`)** — `Employee` / `Department` are framework tables the app reuses and extends; `Customer` / `Product` / `Order` are business tables the app defines.
- **Localized captions and a tenant customization layer** — the Order form's zh-TW captions come from a language resource, and a customization layer renames two of them for this tenant while inheriting the rest. Both are definition files; neither is code.
- **A field change that asks the server** — picking a product on an order line calls the order's business object (`ValueChangeCallback`), which brings back the product's current unit price, a column the lookup window does not show; changing the quantity warns when it exceeds the stock.
- **A company group** — `northwind` is the head company and lets two of its accounts into its subsidiary `nwasia`, which shares the company database and has data of its own.
- **Who created an order** — the order list and form show the creator's name, joined from the account; the server records it and ignores any value a client sends.
- **Permissions the front ends follow** — every form is bound to a permission model named after it; the `demo-ro` account may only read, and may not open products or the Administration forms, so every head hides New, Save and Delete for it and opens records read-only, while the backend refuses the calls anyway.
- **Opening a related record** — on a read-only order, double-click the customer or a line's product to open that record read-only in a dialog. `demo-ro` may not read products, so for it the product is refused with a message, and nothing is requested.
- **One backend, two hosts** — the business object, the repository and the seed live in a class library that the JSON-RPC server and the Blazor Server head both run, on the same definitions and the same database.

## Try it online

| Front end | Link |
|-----------|------|
| Blazor Server, MudBlazor | <https://polhem-northwind.onrender.com/> |
| Blazor WebAssembly, MudBlazor | <https://polhem-northwind.onrender.com/wasm/> |
| Blazor Server, Fluent UI | <https://polhem-northwind.onrender.com/fluent/> |
| Blazor WebAssembly, Fluent UI | <https://polhem-northwind.onrender.com/fluent-wasm/> |
| Avalonia (WebAssembly) | <https://polhem-northwind.onrender.com/web/> |

Sign in with `demo` / `demo`, or `demo-ro` / `demo` for the read-only account. Each sign-in screen links to the other front ends, and on the Blazor heads a line under it links to this repository. It runs on a free host, so the first visit after a quiet spell can take about a minute, and the data resets when the service restarts.

## Running the demo

Requires the **.NET 10 SDK**. The database is SQLite, created and seeded on first run — no setup.

> **The demo's master key is public.** When `POLHEM_MASTER_KEY` is not set, the backend sets it to
> `NorthwindCredentials.DemoMasterKey`, a value published in this repository, so that a fresh clone runs with no setup.
> Anyone can use it to decrypt what it protects. A deployment built from this demo must set its own
> `POLHEM_MASTER_KEY` through its deployment mechanism before the backend starts; see
> [ADR-015](../../maintainers/adr/adr-015-master-key-environment-default.md).

### From VS Code (recommended)

Open the repository, pick **Run Polhem.Northwind (Server + Desktop)** from the Run & Debug dropdown, and press <kbd>F5</kbd>. It builds and launches the JSON-RPC server and the desktop client together.

### From the command line

Two terminals from the repository root:

```bash
# 1. Backend (JSON-RPC on http://localhost:5100)
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Server

# 2. Desktop client
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Desktop
```

Then in the app: **Connect** (the endpoint is pre-filled) → **Sign in** with one of the seeded accounts:

| Account | Password | Culture | What you see |
|---|---|---|---|
| `demo` | `demo` | `en-US` | English captions and formats |
| `demo-tw` | `demo` | `zh-TW` | Traditional Chinese captions (including the tenant's customized ones) and formats |
| `demo-ro` | `demo` | `en-US` | the same data, but read-only (New, Save and Delete are hidden), and products and the Administration forms may not be opened |
| `asia` | `demo` | `en-US` | the subsidiary `nwasia` only; change the company on the sign-in screen to `nwasia` |

The first three accounts belong to the head company, `northwind`, which the sign-in screens fill in, and see the same data there; [the group](#a-company-group) describes the subsidiary. The session takes its language from the account (`st_user.culture`), not from the operating system. The [Blazor Server](#web-client-blazor-server) and [Blazor WebAssembly](#web-client-blazor-webassembly) heads are the exception: their screens follow the sign-in screen's language switch. `demo` and `demo-tw` hold the `OrderClerk` role, which may do everything on every form, and `demo-ro` holds `OrderViewer`, which may read orders, categories, suppliers, customers, shippers, departments and employees, and nothing else. `Define/PermissionModels.xml` declares the models; the roles, their grants and who holds them are `Role.json`, `RoleGrant.json` and `UserRole.json` under `Polhem.Northwind.Backend/SeedData/`, seeded into `st_role`, `st_role_grant` and `st_user_role`. Those three tables are topped up on every start, so a grant added in a later version reaches an existing `northwind.db`. Each account is also linked to an employee (`st_employee.user_rowid`): `demo` to Nancy Davolio, `demo-tw` to Andrew Fuller and `demo-ro` to Janet Leverling, so **Me** on an order's salesperson in the query pane lists that account's own orders. In `nwasia`, `demo`, `demo-tw` and `asia` hold `OrderClerk`, and `asia` is linked to the employee `A001`. The seeder writes a link only when the account has none and the employee is not linked to an existing user.

### Web client (Avalonia WASM)

The same UI also runs in the browser via the **Avalonia Browser** head — the same `App`, view
models and views compiled to WebAssembly. It needs the `wasm-tools` workload
(`sudo dotnet workload install wasm-tools`) and the running server above, then:

```bash
# Web client dev server (Avalonia WASM on http://localhost:5200)
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Browser
```

Open <http://localhost:5200/> and connect / sign in the same way. See
[`Polhem.Northwind.Browser/README.md`](Polhem.Northwind.Browser/README.md) for the WASM-specific wiring
(localStorage endpoint, async connect, overlay dialogs, publish notes).

### Web client (Blazor Server)

**`Polhem.Northwind.Blazor`** renders the same forms with `Polhem.Web.Blazor.Mud` on the `Polhem.Web.Blazor.Server` host: MudBlazor in the browser, the
components running on the server. It runs the backend in its own process, from `Polhem.Northwind.Backend`, so it needs
no other server:

```bash
# Blazor Server head (http://localhost:5300)
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Blazor
```

Open <http://localhost:5300/>, pick the language, then sign in with one of the accounts above. What differs from the
Avalonia heads:

- **The backend is in process** (`UseLocalProvider`), on the same `Define/` and the same `northwind.db` as
  `Polhem.Northwind.Server`, so an order saved here shows in the desktop head. Local calls skip the API key and
  protection-level checks, which suits a site whose users are all trusted; signing in and the form permissions above
  still apply. To call a running `Polhem.Northwind.Server` over JSON-RPC instead, start it and run the head with
  `--Northwind:Mode=Remote`; the endpoint and the API key are in `appsettings.json`.
- **The language is chosen before sign-in, not taken from the account.** A Blazor Server connection keeps the culture
  it started with, and the sign-in lives in that connection, so applying the account's culture would mean reloading the
  page and signing out. The sign-in screen's switch therefore stores the language in a cookie and reloads the page,
  while nobody is signed in. Until someone uses it, the browser's language decides. Every account then sees the
  language the switch shows: `demo-tw` signed in under English sees English screens, with only its Chinese user name
  from the data, and `demo` signed in under 繁體中文 sees Traditional Chinese ones.
- **The sign-in lives in the browser tab's connection.** Reloading the page or opening a new tab signs in again.
- The shell (sign-in, the menu from `MenuSettings.xml`, one routed page for every form) is this head's own code;
  the forms are the framework's `FormPage`.

### Web client (Blazor Server, Fluent UI)

**`Polhem.Northwind.BlazorFluent`** renders the same forms with [`Polhem.Web.Blazor.Fluent`](../../src/Polhem.Web.Blazor.Fluent/README.md).
It is a Razor class library rather than a site of its own: the Blazor Server head above mounts it under `/fluent/`,
as a second Blazor app in its process, so both share the backend, the sign-in options and the language cookie. Run
that head and open <http://localhost:5300/fluent/>.

### Web client (Blazor WebAssembly)

**`Polhem.Northwind.BlazorWasm`** renders the same forms with the same `Polhem.Web.Blazor.Mud` package on the
`Polhem.Web.Blazor.Wasm` host: the components run in the browser and call `Polhem.Northwind.Server` over JSON-RPC. It needs the
running server above:

```bash
# Blazor WebAssembly head (http://localhost:5600)
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.BlazorWasm

# The same head on Fluent UI (http://localhost:5700)
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.BlazorFluentWasm
```

The endpoint and the API key are in `wwwroot/appsettings*.json`; an empty endpoint means `/api` on the page's own origin.
The server's development-only CORS policy lets this port call it. Signing in works as on the Blazor Server head: the
language is picked on the sign-in screen, and a reload signs out. See
[`Polhem.Web.Blazor.Wasm`](../../src/Polhem.Web.Blazor.Wasm/README.md) for what this host requires and what it cannot call.

### All the web clients in one site (the Demo environment)

Run the Blazor head in the `Demo` environment and it also serves the JSON-RPC endpoint at `/api` and the three
published WASM bundles, all from one process and one origin. Where each front end is served is
[`Shared/NorthwindDemoSite.cs`](Shared/NorthwindDemoSite.cs), a file linked into every head of the site. This is the shape of the public demo site: the WASM heads reach `/api` without a CORS policy, and every front
end reads the same `northwind.db`, so a record saved in one shows in the others.

```bash
# 1. Publish the WASM heads once (needs the wasm-tools workload)
dotnet publish apps/Polhem.Northwind/Polhem.Northwind.Browser -c Release -o artifacts/northwind-browser
dotnet publish apps/Polhem.Northwind/Polhem.Northwind.BlazorWasm -c Release -o artifacts/northwind-blazor-wasm
dotnet publish apps/Polhem.Northwind/Polhem.Northwind.BlazorFluentWasm -c Release -o artifacts/northwind-fluent-wasm

# 2. Blazor head in the Demo environment (http://localhost:5400)
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Blazor --launch-profile Demo
```

Open <http://localhost:5400/>; the sign-in screen of each front end links to the other four, and only on this site.
The Avalonia head opens them in a new tab, as its shell opens every link through the browser's launcher, and it
pre-fills the same-origin `/api` endpoint when it is served under `/web/`. `Northwind:BrowserBundle`,
`Northwind:BlazorWasmBundle` and `Northwind:FluentWasmBundle` name the bundle folders (the `wwwroot` of each publish
output); the `Demo` launch profile points them at the commands above, and the host refuses to start when a folder has
no `index.html`.

Because every account's password is public there, the Demo environment also behaves like a public site: failed sign-ins never lock an account,
error responses carry the fixed messages rather than exception text, `/api` and the opening of a Blazor connection (on either Blazor Server head) are
rate-limited per client address (read from the `CF-Connecting-IP` header of the Cloudflare edge in front of the host), and `/api` refuses
batches and bodies over 1 MB. Since an operator manages the installation, the host also refuses to start while the
deployment has any operator account (`db operator add`). `Demo/NorthwindDemo.cs` has the details.

No visitor can change the shared accounts or what they work through, whether the change comes from a front end or straight from `/api`: the
`demo`, `demo-tw`, `demo-ro` and `asia` accounts cannot be edited or disabled, their passwords cannot be changed or reset and their access to `nwasia` stays as it is, the
seeded roles cannot be changed or deleted, no other role can list a seeded account, and permission models are read-only.
The answer says why. Accounts and roles a visitor adds work as usual, so every account command can be tried on them.
`Demo/SharedAccounts.cs` has the details; the development hosts have none of these limits.

The same site runs as one container, built from the repository root with [`Dockerfile`](Dockerfile). The database
lives inside the container and is seeded at startup, so a new container starts from the seed data again:

```bash
docker build -f apps/Polhem.Northwind/Dockerfile -t polhem-northwind-demo .
docker run --rm -p 8080:8080 polhem-northwind-demo    # http://localhost:8080/ and the other paths above
```

### Mobile clients (Avalonia iOS / Android)

The same UI also runs on iOS and Android as Avalonia single-view heads, against the same server
above. **Debug** is the convenient default below (no signing, fast iteration). Release builds keep
the SDK's default partial trimming, which Polhem supports: `Polhem.Definition` ships an
`ILLink.Descriptors.xml` that keeps the definition types `XmlSerializer` reaches by reflection.
Full trimming and NativeAOT are not supported, and a build configured for them gets the
`POLHEM9004` warning. Shipping to a physical iOS device additionally needs an Apple Developer
signing identity. The
screen reflows responsively — single-column forms and card lists on a narrow screen — and on
Android the hardware / gesture back button unwinds record → tab before exiting.

```bash
# iOS simulator (needs the ios workload + Xcode; start a simulator first)
dotnet build apps/Polhem.Northwind/Polhem.Northwind.iOS -t:Run -f net10.0-ios -c Debug

# Android emulator (needs the Android SDK + JDK 17; start an AVD first)
dotnet build apps/Polhem.Northwind/Polhem.Northwind.Android -t:Run -f net10.0-android -c Debug
```

On the **Android emulator** the host machine is reached at `10.0.2.2` (not `localhost`), so set the
endpoint to `http://10.0.2.2:5100/api`; the manifest enables cleartext HTTP for development. On the
**iOS simulator** use `http://localhost:5100/api` (ATS allows arbitrary loads in dev).

> The first run of either host creates `northwind.db` next to `Define/` (`apps/Polhem.Northwind/northwind.db`, where `.gitignore` covers it) and seeds a Northwind subset, enough rows that the lists span several pages. The rows come from Microsoft's [sql-server-samples](https://github.com/microsoft/sql-server-samples) (MIT), with the order statuses, codes and employees adapted to this demo. An existing database keeps its rows, so delete it to get new seed data; `Define/DatabaseSettings.xml` names it under `|DataDirectory|`, which the backend points there. Delete that file to reseed from scratch. A `northwind.db` left in `Polhem.Northwind.Server/` by an earlier version is no longer read and can be deleted.
>
> The desktop and mobile heads remember the endpoint and the API key in the framework's default `FileEndpointStorage`: a per-user folder named after the head's entry assembly (for example `Polhem.Northwind.Desktop`) under the local application data directory. Where that directory is on each platform is described on `FileEndpointStorage` in `Polhem.UI.ApiBridge`. The browser head keeps them in `localStorage` instead.

## Screenshots

The same Order form rendered by all four Avalonia heads — same definitions, same controls, only the platform shell differs.

**Desktop and Browser (WASM):**

| Desktop | Browser |
|---|---|
| ![Desktop — order detail](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/desktop-order-detail.png) | ![Browser — order detail](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/browser-order-detail.png) |

**iOS and Android:**

| | iOS | Android |
|---|---|---|
| **Order list** | ![iOS — order list](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/ios-order-list.png) | ![Android — order list](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/android-order-list.png) |
| **Order detail** | ![iOS — order detail](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/ios-order-detail.png) | ![Android — order detail](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/android-order-detail.png) |

## The forms

| Menu | ProgId | Table | Layer | Highlights |
|------|--------|-------|-------|-----------|
| Categories | `Category` | `ft_category` | business | plain master, zero code |
| Suppliers | `Supplier` | `ft_supplier` | business | plain master |
| Customers | `Customer` | `ft_customer` | business | plain master |
| Shippers | `Shipper` | `ft_shipper` | business | plain master |
| Products | `Product` | `ft_product` | business | **two lookups** (Supplier + Category) |
| Departments | `Department` | `st_department` | framework system | reused framework table |
| Employees | `Employee` | `st_employee` | framework system + extension | framework fields + `title` / `hire_date`; `dept` lookup carries the department manager as supervisor |
| Orders | `Order` | `ft_order` + `ft_order_detail` | business (master-detail) | **three master lookups** (Customer / Employee / Shipper) + per-row **product lookup** that calls back for the price; the one `OrderBO` |
| Audit Rules | `AuditRule` | `st_audit_rule` | framework system | per-form audit overrides, under Administration; framework business object |
| Permission Models | `PermissionModel` | `st_permission_model` + its rules and members | framework system (master-detail) | the company's own permission models; framework business object |
| Users | `User` | `st_user` | framework system | the company's accounts; an account is disabled, never deleted; framework business object |
| Roles | `Role` | `st_role` + `st_role_grant` + `st_user_role` | framework system (master-detail) | what each role grants and who holds it; framework business object |

## Framework system tables vs business tables (`st_` / `ft_`)

The table prefix records **who owns the table, not which database it lives in**:

- **`st_` — framework / system tables.** Shipped by the framework, shared across applications, relied on by framework features (permissions, organization). `Employee` (`st_employee`) and `Department` (`st_department`) are framework tables. The app copies their definitions from the framework defaults into its own `Define/` (the same way a new project is scaffolded), keeps the standard fields, and *extends* them — `Employee` adds `title` and `hire_date`.
- **`ft_` — business tables.** Defined by this application: `Category`, `Supplier`, `Customer`, `Shipper`, `Product`, `Order`, `Order Details`.

`Order → Employee` is the interesting cross-layer edge: a business table (`ft_order`) points at a framework system table (`st_employee`) — the salesperson on an order is a framework employee.

### Which database (`common` / `company` / `log`)

The prefix says who *owns* a table; a separate axis says which *database* it lives in. A `FormSchema`'s `CategoryId` selects the database scope, and it has exactly three values:

- **`company`** — per-company data: the `ft_` tables, the org tables `st_department` / `st_employee` (an application's employees belong to that company), and the accounts, roles and grants (`st_user`, `st_role`, `st_user_access` and the tables with them), since an account belongs to a company. The router resolves company scope through the session's company to the company database.
- **`common`** — cross-company shared framework tables: sessions, the cache-notify signal, definition storage, tenants, companies, operators and API keys. Not application data.
- **`log`** — the audit trail: one table each for logins, data changes, reads, and API / database anomalies. Production deployments usually give this its own database, because it grows on a different curve from business data and is read by different people.

**The two axes are orthogonal**: `st_department` / `st_employee` are framework-owned tables (`st_` prefix) that live in the **company** database, because a company's employees are that company's data. Tying "who owns it" to "where it lives" is what breaks on a multi-company deployment.

All three categories are registered in `Define/DbCategorySettings.xml`, and the seeder builds every table listed there — which is what makes adding a table pure XML.

All three databases point at the same `northwind.db` file, and both companies share the company database, where every row carries the id of its company. **The category is what the framework routes on, so moving the audit trail to its own database later is a change to `DatabaseSettings.xml`, and moving a company means its data and the database its `st_company` row names — not one form definition has to change.**

### A company group

The seeder makes `northwind` the head company of the deployment's only tenant, which makes its companies a group. It also creates the subsidiary `nwasia` (Northwind Asia), with a few master records, employees and orders of its own:

| Account | Belongs to | `northwind` | `nwasia` |
|---|---|---|---|
| `demo`, `demo-tw` | `northwind` | yes | yes, let in by the head company |
| `demo-ro` | `northwind` | yes | no |
| `asia` | `nwasia` | no | yes |

To see it, sign in to `northwind` as `demo` and look at the orders, then sign out, change the company to `nwasia` and sign in with the same account and password: the lists show the subsidiary's data only. The **Created By** column of the order list names the account that added each order, the head company's accounts included. `sys_insert_user_rowid` holds it: `OrderBO` writes it when an order is added and keeps it afterwards.

An existing `northwind.db` gets the tenant, the subsidiary, the grants and the new column at the next start; its orders from before have no recorded creator and show it blank. A grant or a role removed from a seeded account comes back at the next start. How to set up a group of your own, and the other arrangements, are in [Deployment Scenarios](../../docs/en/guides/deployment-scenarios.md).

### Sign-in names the company

An account belongs to a company, so `Login` takes the company with the user id and the password, and the session it creates belongs to that company: the customization code, the roles and the record-scope row ids are read at sign-in. The sign-in screens start with `northwind` filled in, and the user types `nwasia` to sign in to the subsidiary.

**Sign-in runs entirely on framework code.** The application substitutes no service and overrides no method:

- **Authentication** is the framework's own `st_user` check in the company's database. The seeder writes the `demo`, `demo-tw` and `demo-ro` accounts of `northwind` and the `asia` account of `nwasia` on first start (and adds any of them to an existing `northwind.db` that lacks it), with the password hashed through `PasswordHasher` at seed time (not a literal hash, which would silently stop matching the first time the hashing parameters change). Comparing an account and a password is the same operation in every deployment, so it belongs to the framework.
- **The company** is the framework's own `st_company` row, which the seeder writes too. `Login` checks that the company exists and is enabled and that the account belongs to it or was let in by the head company, and snapshots roles and the employee context onto the session.

That `st_user` row also carries `time_zone` and `culture`, so the session takes its zone, and the client its language, from the **user** rather than from the server or a deployment default. The Blazor Server head's screens are the one exception, [described with that head](#web-client-blazor-server).

> **Do not stamp the company yourself, not even with a single company.** An earlier version of this demo, which had one company, stamped `SessionInfo.CompanyId` in an overridden `Login`, and it cost more than it saved, in two ways that were both silent. Company-keyed lookups such as the per-form audit rules below resolve the company through `st_company`, so with no row there they returned "no rules" and every rule was ignored. And the framework's sign-in persists the company onto the `st_session` seed, which an application cannot do for itself; without it the company survived only in the cache, so a server restart handed the client back a session that authenticated but could not open a single company-scoped form.

### The audit trail, with zero application code

With auditing enabled in `SystemSettings.xml`, **every successful, failed and locked-out sign-in lands in `st_log_login` automatically**, again with no application code: the framework's own `Login` writes one record on each of those three paths. The demo sets `UseBackgroundWriter` to `false` so a record is visible the moment sign-in returns; a production host keeps the default batch writer.

**Which forms are audited is a per-form decision, not one switch for everything.** `SystemSettings.xml` sets the deployment-wide defaults — this demo records changes and does not record reads — and `st_audit_rule` overrides them one form at a time. The seeder writes three rows to make the mechanism visible: `Order` and `Customer` turn read logging **on** against the deployment default and mark their entries sensitive; `Category` turns change logging **off**, because reference data churn is noise in an audit trail. Every other form carries no row and simply inherits. The rules live in the company database and are edited through the **Audit Rules** form under Administration.

> The form belongs to the framework's `AuditRule` permission model, and the demo grants that model to `OrderClerk`, so `demo` and `demo-tw` can edit the rules and `demo-ro` cannot open them. Enforcement is fail-closed: without a grant nobody could open the form. **A real deployment grants it to an administrator role**: anyone who can edit these rules can decide what is and is not recorded.

## Northwind → polhem model mapping

Northwind is a normalized relational schema; polhem is a `sys_rowid` (Guid) relation model. The demo borrows Northwind's business case and data, but the keys and relations follow polhem conventions:

| Northwind | polhem convention |
|-----------|----------------|
| text / int primary key (`CustomerID='ALFKI'`, `ProductID=17`) | `sys_id` (string business code) + `sys_rowid` (Guid relation key) + `sys_no` (auto-increment) |
| name column (`CompanyName`, `ProductName`) | `sys_name` |
| foreign key (`Orders.CustomerID`) | `customer_rowid` (Guid) + `RelationProgId="Customer"` + field mappings that fill `ref_customer_id` / `ref_customer_name` |
| composite-key detail (`Order Details`: OrderID+ProductID) | `sys_rowid` PK + `sys_master_rowid` (→ Order) + `product_rowid` (lookup → Product) + quantity / price |
| employees | framework `st_employee`: framework fields + Northwind data columns; the manager comes from the department, not a `ReportsTo` self-relation |

## What is definition, what is framework, what is application code

This is the whole argument in one table.

| Behavior | Source | Where |
|----------|--------|-------|
| Form layout, field editors, labels | **definition** | `FormLayout`, one stored file per form (`FormLayoutGenerator` drafts it from the `FormSchema` at design time); labels from the `FormSchema` |
| List columns and browsing | **definition** | `FormSchema.ListFields` |
| Database table + indexes | **definition** | `TableSchema` |
| Insert / update / delete dispatch | **framework** | `FormBusinessObject` + repository |
| Lookup dialog, foreign key write-back, JOIN reload | **definition + framework** | relation field + `RelationFieldMappings`; framework `GetLookup` |
| Master-detail save as one unit | **framework** | repository, driven by the multi-table `FormSchema` |
| Order's required fields, at-least-one-line check, per-line amount and order total | **definition** | `Order.FormSchema.xml`: `Rules` (`FormRule`) and `ValueExpression` fields |
| A picked product's unit price on the order line | **definition + framework** | `ValueChangeCallback` + a `LookupOnly` mapping; framework `FieldValueChange` |
| Who may create, read, update and delete each form's records | **definition + framework** | `ProgramSettings.xml` (the actions each form offers), `PermissionModels.xml` (which model each form belongs to), the role tables; framework enforcement, front-end degradation |
| progId to business-object and repository binding | **definition** | `ProgramSettings.xml` (the type registry) |
| Navigation menu (grouped form list) | **definition** | `MenuSettings.xml` |
| Localized captions and display names | **definition** | `Define/Language/{lang}/{progId}.Language.xml` |
| Per-tenant caption overrides | **definition** | `Customize/{customizeId}/Language/…`, resolved per key |
| Login / session / encryption | **framework** | `SystemBusinessObject`, API pipeline |
| **Order number, status transitions, creator, stock warning** | **application code** | `OrderBO` (the only business logic in the app) |

The single C# business object, [`OrderBO`](Polhem.Northwind.Backend/BusinessObjects/OrderBO.cs), overrides `GetNewData`, `DoBeforeSave` and `FieldValueChange` to add what a generic form cannot express. Its pure rules are factored into [`OrderRules`](Polhem.Northwind.Backend/BusinessObjects/OrderRules.cs) and [`OrderDataSet`](Polhem.Northwind.Backend/BusinessObjects/OrderDataSet.cs), kept free of database dependencies and separate from the orchestration.

Its database queries live in [`IOrderRepository`](Polhem.Northwind.Backend/Repositories/IOrderRepository.cs) / [`OrderRepository`](Polhem.Northwind.Backend/Repositories/OrderRepository.cs), bound to the *same* registry entry as the business object — one progId, one business object, one repository. That is the style template for a form that needs data access beyond the generated CRUD: extend `IDataFormRepository` rather than replace it, derive from `DataFormRepository`, and let the business object ask for it by interface (`CreateFormRepository<IOrderRepository>()`). Keeping the SQL out of the business object is also what let these queries route to the order's own company database instead of the one the business object happened to name.

## Localization and the tenant customization layer

The Order form is captioned twice over. `FormSchema` carries the English captions inline, so
English needs no resource file at all — a missing key leaves the schema's own text in place.
`Define/Language/zh-TW/Order.Language.xml` supplies the zh-TW captions, keyed by the same
convention everywhere (`Schema.DisplayName`, `Table.{table}.DisplayName`, `Field.{field}.Caption`).
The status names work the same way: the `status` field keeps English `ListItems` inline and names
the `OrderStatus` enum (`LangEnumName`), which only the zh-TW file defines, so English falls back to
the inline items. Sign in as `demo-tw` to see them: the session's culture comes from that account's `st_user` row.

Which language an Avalonia client shows is the signed-in **account's** culture: `Login` returns the
`st_user.culture` value, and `ClientInfo.ApplyLoginResult` makes it the client's UI culture. The
seeded `demo` account is `en-US` (`NorthwindCredentials.Culture`), so it opens in English; the
seeded `demo-tw` account is `zh-TW` (`NorthwindCredentials.ZhTwCulture`). To see the zh-TW captions
and the tenant's caption overrides below, sign out and sign in as `demo-tw`. The Blazor Server head
[does not apply the account's culture](#web-client-blazor-server); there, pick 繁體中文 on the sign-in screen.

On top of that sits the customization layer. The demo company names a customization code
(`NorthwindCredentials.CustomizeId`), the session picks it up at sign-in, and every definition
lookup then consults `Customize/{customizeId}/` before the packaged `Define/` tree. This tenant
calls its customers 經銷商, so its zh-TW resource declares exactly two keys:

```xml
<LanguageItem Key="Field.customer_rowid.Caption" Value="經銷商" />
<LanguageItem Key="Field.ref_customer_name.Caption" Value="經銷商名稱" />
```

Everything else on the form still resolves against the packaged resource — **language text is
overridden per key, not per file** — so a caption the package adds later reaches this tenant
without touching its customization. Layouts and menus work the opposite way (whole file wins),
because a partial merge of a visual arrangement has no intuitive answer. This tenant uses that too:
`Customize/northwind-demo/FormLayout/Order.FormLayout.xml` replaces the packaged Order layout and
leaves the salesperson, shipper and freight off the master block.

Two independent things gate the layer, and clearing either returns the demo to a plain packaged
deployment with no other change: the session's customization code, and `PathOptions.CustomizePath`
in [`NorthwindBackend`](Polhem.Northwind.Backend/NorthwindBackend.cs). Companies map many-to-one onto
a customization code, so one code shared by many companies is the normal arrangement. In the
demo only `northwind` has one; `nwasia` has none and shows the packaged definitions.

Assembling all of this is the client's job, not the server's: the APIs serve definitions exactly
as stored, and `FormDefinitionLoader` fetches both layers, applies the overlay, and hands the view
a localized schema. One switch covers the whole client — `ClientInfo.UseDefinitionLoader`, on by
default. The shell the demo runs on, [`Polhem.UI.Avalonia.Shell`](../../src/Polhem.UI.Avalonia.Shell/README.md),
registers `AddPolhemUIApiBridge()` in `UIServices.Provider`, and the record form, the list and the
lookup dialog all read their definitions from the `IFormDefinitionSource` it registers, which goes
through `ClientInfo.DefinitionLoader`. With it off,
a view renders the definitions as stored: English captions, and the packaged layout from
`Define/FormLayout/` instead of the tenant's.

## Closing chapter: add a Region form in 30 minutes, with zero code

Northwind has a `Region` table the demo leaves out — so you can add it yourself. You will add **definition files, settings entries and seed rows for its grants only, no code**, then restart and get a fully working CRUD screen.

### 1. The table — `Define/TableSchema/company/ft_region.TableSchema.xml`

A region is business data, so it goes in the **company** category (`TableSchema/company/`), alongside the other `ft_` tables.
Like every company table it carries `sys_company_id`, the company a row belongs to, and its unique index starts with it,
so two companies sharing a database can each have a region `N`. The form repository fills and filters the column itself,
so the form below does not list it. A table without it fails as soon as the form reads it.

```xml
<?xml version="1.0" encoding="utf-8"?>
<TableSchema xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" TableName="ft_region" DisplayName="Region">
  <Fields>
    <DbField FieldName="sys_no" Caption="Sequence" DbType="AutoIncrement" />
    <DbField FieldName="sys_rowid" Caption="Row ID" DbType="Guid" />
    <DbField FieldName="sys_company_id" Caption="Company Id" DbType="String" Length="10" />
    <DbField FieldName="sys_id" Caption="Region Code" DbType="String" Length="20" />
    <DbField FieldName="sys_name" Caption="Region Name" DbType="String" Length="50" />
  </Fields>
  <Indexes>
    <DbTableIndex Name="pk_{0}" Unique="true" PrimaryKey="true">
      <IndexFields><IndexField FieldName="sys_no" /></IndexFields>
    </DbTableIndex>
    <DbTableIndex Name="rx_{0}" Unique="true">
      <IndexFields><IndexField FieldName="sys_rowid" /></IndexFields>
    </DbTableIndex>
    <DbTableIndex Name="uk_{0}" Unique="true">
      <IndexFields><IndexField FieldName="sys_company_id" /><IndexField FieldName="sys_id" /></IndexFields>
    </DbTableIndex>
  </Indexes>
</TableSchema>
```

### 2. The form — `Define/FormSchema/Region.FormSchema.xml`

```xml
<?xml version="1.0" encoding="utf-8"?>
<FormSchema xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" ProgId="Region" DisplayName="Region" CategoryId="company" ListFields="sys_id,sys_name">
  <Tables>
    <FormTable TableName="Region" DbTableName="ft_region" DisplayName="Region">
      <Fields>
        <FormField FieldName="sys_no" Caption="Sequence" DbType="AutoIncrement" Visible="false" />
        <FormField FieldName="sys_rowid" Caption="Row ID" DbType="Guid" Visible="false" />
        <FormField FieldName="sys_id" Caption="Region Code" DbType="String" />
        <FormField FieldName="sys_name" Caption="Region Name" DbType="String" />
      </Fields>
    </FormTable>
  </Tables>
</FormSchema>
```

### 3. The layout — `Define/FormLayout/Region.FormLayout.xml`

The file is named after the progId, not the table. The runtime renders this file and **fails when it is absent** — it does not derive a layout from the `FormSchema`. `FormLayoutGenerator` (or **Generate FormLayout** in the DefineEditor tool) drafts one from the schema at design time; the result is saved and edited like any other definition.

```xml
<?xml version="1.0" encoding="utf-8"?>
<FormLayout xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" LayoutId="Region" ProgId="Region" Caption="Region">
  <Sections>
    <LayoutSection Name="Main" Caption="Region">
      <Fields>
        <LayoutField FieldName="sys_id" Caption="Region Code" />
        <LayoutField FieldName="sys_name" Caption="Region Name" />
      </Fields>
    </LayoutSection>
  </Sections>
</FormLayout>
```

### 4. Register the table — add to the company category in `Define/DbCategorySettings.xml`

```xml
<TableItem TableName="ft_region" DisplayName="Region" />
```

This is what makes the seeder build the table on the next start (it builds every table registered here, into the database the category maps to).

### 5. Register the program and grant it — add to `Define/ProgramSettings.xml`

```xml
<ProgramItem ProgId="Region" DisplayName="Regions" Actions="Create Read Update Delete" />
```

`ProgramSettings.xml` is the type registry: it lists each progId with the actions it offers and the types bound to it — a business object and a repository. `Actions` is what makes the form usable: a progId with no entry, or an entry without `Actions`, offers nothing, so every call to it is refused. The types are optional; without them the form gets the framework default (`FormBusinessObject` and the default form repository). Here only `Order` binds its own types, and `AuditLog` names the framework's audit-log business object.

A user also needs a role that grants the actions. Region belongs to no model in `PermissionModels.xml`, so it is its own model, `Region`. Add its grants to the array in `Polhem.Northwind.Backend/SeedData/RoleGrant.json`, one row per action (1 create, 2 read, 4 update, 8 delete); the seeder writes them at the next start:

```json
{ "role_id": "OrderClerk", "model_id": "Region", "action": "1", "scope": "0" },
{ "role_id": "OrderClerk", "model_id": "Region", "action": "2", "scope": "0" },
{ "role_id": "OrderClerk", "model_id": "Region", "action": "4", "scope": "0" },
{ "role_id": "OrderClerk", "model_id": "Region", "action": "8", "scope": "0" }
```

Or leave the file alone and, after the restart, add the same grants to `OrderClerk` in the **Roles** form as `demo`, then sign in again.

### 6. Put it on the menu — add to `Define/MenuSettings.xml`

```xml
<MenuEntry Id="region" Caption="Regions" Order="60" ProgId="Region" />
```

Add it inside the `master-data` folder. `Id` is the node key and must be unique across the whole menu tree; it is separate from `ProgId` so the same program can appear in more than one place.

### 7. Restart

Restart the server (it creates `ft_region`) and the desktop client. Sign in as `demo`: **Regions** is now in the left menu under Master Data, with working list, new, edit, delete, and a unique-code check per company from the `uk_` index — all from definition edits and the grants, without writing any code.

To create the table without starting the demo, run `dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Server -- db upgrade --table ft_region`,
or DefineEditor's **Upgrade Database**; both open the same `northwind.db` as the running hosts.

### Or describe it in Excel

Steps 1 to 6, except the grants of step 5, can also come from a workbook. `dotnet polhem forms template --out Region.xlsx` writes an empty one;
fill in the Form sheet and the fields, then `dotnet polhem forms import Region.xlsx --define apps/Polhem.Northwind/Define`
writes every file above, filling in the system fields and the table name by convention, and registers the form with its actions.
Add the grants as in step 5, then restart as in step 7. See
[Modeling Forms in Excel](../../docs/en/guides/excel-form-modeling.md).

## Project layout

```
apps/Polhem.Northwind/
├── Define/                       definitions — the source of truth (no project, read by the server)
│   ├── FormSchema/               one form per file
│   ├── FormLayout/               one stored layout per form
│   ├── TableSchema/{common,company,log}/  one folder per category
│   ├── SystemSettings.xml        deployment settings (auditing, security keys, defaults)
│   ├── CurrencySettings.xml      currencies and their rounding
│   ├── DatabaseSettings.xml      the common + company + log databases
│   ├── DbCategorySettings.xml    which tables exist, per category (drives schema build)
│   ├── ProgramSettings.xml       the type registry (progId to business object + repository)
│   ├── PermissionModels.xml      the permission model each form is bound to
│   ├── MenuSettings.xml          the navigation menu (folders, order, captions)
│   └── Language/{lang}/          localized captions, one file per progId
├── Customize/{customizeId}/      the tenant customization layer (same shape as Define/; holds only what it overrides)
├── Polhem.Northwind.Backend/        the backend both hosts run: OrderBO, its repository, the seeder and seed data
├── Polhem.Northwind.Server/         JSON-RPC host of the backend, for the Avalonia and Blazor WebAssembly heads
├── Polhem.Northwind.Blazor/         Blazor Server head (Polhem.Web.Blazor.Mud), running the backend in process
├── Polhem.Northwind.BlazorFluent/   the same application on Polhem.Web.Blazor.Fluent, mounted by Polhem.Northwind.Blazor under its own path
├── Polhem.Northwind.BlazorWasm/     Blazor WebAssembly head (Polhem.Web.Blazor.Mud), a JSON-RPC client of the server
├── Polhem.Northwind.BlazorFluentWasm/  the same Blazor WebAssembly head on Polhem.Web.Blazor.Fluent
├── Shared/                          the paths of the front ends on the public demo site and the links between them, and the Blazor heads' layout with its "Built with Polhem" line
├── Polhem.Northwind.UI/             NorthwindApp: the demo's options for the shared shell (Polhem.UI.Avalonia.Shell)
├── Polhem.Northwind.Desktop/        desktop entry point (Avalonia.Desktop)
├── Polhem.Northwind.Browser/        web entry point (Avalonia WASM)
├── Polhem.Northwind.iOS/            iOS entry point (Avalonia.iOS)
├── Polhem.Northwind.Android/        Android entry point (Avalonia.Android)
└── Dockerfile                       the public demo site as one container
```
