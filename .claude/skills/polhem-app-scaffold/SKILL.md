---
name: polhem-app-scaffold
description: "Wire up a standalone Polhem backend app or demo on the public Polhem packages: database scoping (common vs company), the company context after sign-in, the seeder, ProgramSettings and MenuSettings, and the recurring pitfalls. Use for \"start a Polhem app / backend\", \"build a demo that will graduate to its own repository\", \"configure DatabaseSettings / DbCategorySettings / the company database\", \"how Polhem splits common and company\", even without the word scaffold."
---

# Standalone Polhem backend wiring

Building a standalone Polhem backend (typically a demo that will
"graduate" into its own repository, or a production app) means wiring up a dozen or so things yourself that are easy
to miss or get wrong. These are not arbitrary choices; **they are fixed conventions**. This skill pins them down and
marks `apps/Polhem.Northwind/` as the complete implementation to compare against.

> **Reference implementation**: `apps/Polhem.Northwind/` (Server / UI / Desktop + `Define/`). Every part can be read
> against its counterpart file there.

## When to use

- Starting a backend / demo that depends only on public `Polhem.*` packages (or ProjectReference) and
  (e.g. a demo that will later move to its own repository)
- You need to write your own host bootstrap (`AddXxxBackend` / `UseXxxBackend`)
- You need to set up multi-database scope (common / company), the company context, and the seeder correctly

## When not to use

- You only need "a JSON-RPC server + client round trip that runs", with no business tables or seeder →
  **`polhem-jsonrpc-backend`** (it is also the authoritative source for this file's bootstrap and sign-in templates)
- A pure MAUI / Avalonia front-end skeleton → **`maui-app-scaffold`** / `avalonia-*` (front-end heads, no backend
  wiring)
- You just want to "add a form" to an app that is already wired → **`polhem-add-form`**
- Adding a cross-layer BO method → **`polhem-add-bo-method`**

## Division of labour with related skills

| Skill | Handles |
|-------|---------|
| **`polhem-app-scaffold`** (this skill) | Adds DB scoping + company context + seeder on top of the items below |
| `polhem-jsonrpc-backend` | **Authoritative templates for host bootstrap / the `db` commands and the first account / a custom credential check / client calls** |
| `polhem-add-form` | Adding a form to an already-wired app (FormSchema/FormLayout/TableSchema/registration/menu) |
| `polhem-scaffold-from-formschema` | Generating layout/language/tableschema sidecars from one FormSchema |
| `demo-smoke` | End-to-end smoke test once wired |

> This skill's BO axis is **`FormBusinessObject`** (ERP definition-driven CRUD);
> `polhem-jsonrpc-backend`'s is **`BusinessObject`** (custom RPC actions). The two can coexist in the same host.

---

## Part 1 — DB scoping (the most critical, the easiest to get wrong)

> **CategoryId is not a free-form string; it is the DB scope selector.** `RepositoryFactory.ParseCategoryId`
> only accepts `common` / `company` / `log` (`DbCategoryIds`); anything else throws `Unknown schema.CategoryId`.
> Putting business tables under `common` is wrong (this was the main fix when Polhem.Northwind was wired up). See
> `.claude/rules/database.md` for the two orthogonal axes, table prefix and CategoryId.

| Scope | What goes here | How it resolves |
|-------|----------------|-----------------|
| **`company`** | **Business data**: `ft_*`, plus the framework's per-company tables: the organization tables `st_department` / `st_employee`, the accounts `st_user`, and the roles and grants | The router goes `session.CompanyId → ICompanyInfoService.Get → CompanyInfo.CompanyDatabaseId` |
| **`common`** | Framework tables shared across companies (`st_company`, `st_tenant`, `st_session`, `st_cache_notify`). **Not application data** | Fixed databaseId `"common"` (the framework enforces `DatabaseItem.Id == CategoryId == "common"`) |
| `log` | Audit / operation log | Fixed `"log"` |

Three things to put in place:
1. **FormSchema**: business tables use `CategoryId="company"`.
2. **TableSchema folder = CategoryId**: `TableSchema/company/*.xml` (framework tables stay in `TableSchema/common/`).
   Wrong folder → the seeder cannot find it / builds it in the wrong database.
3. **DatabaseSettings**: keep `common` (Id==CategoryId=="common") + add a `company` DatabaseItem. For a single-company
   demo both can point at **the same SQLite file** to stay single-file; only a real multi-company setup needs separate
   databases.

```xml
<!-- DbCategorySettings.xml: business tables go under the company category -->
<DbCategory Id="company" DisplayName="...Company Database">
  <Tables><TableItem TableName="ft_xxx" DisplayName="..." /> ... </Tables>
</DbCategory>
```

## Part 2 — Host bootstrap (`AddXxxBackend` / `UseXxxBackend`)

> **For the template see the `polhem-jsonrpc-backend` skill's `references/backend-bootstrap.md`** (provider/dialect
> registration, `AddPolhemBackend`, the master key, the `db` commands, `MapJsonRpc`).
> That file is the single authoritative source; this file does not duplicate it.

On top of that template, **this scenario (company scope + seeder) adds no service overrides**. Northwind registers
nothing after `AddPolhemBackend`: sign-in and company lookup both run the framework's own
implementations against rows the seeder writes (Part 3). What it does add:

1. **Every framework table is defined and registered.** `AddPolhemBackend` writes the default definitions the app lacks
   (skip-if-exists), the `TableSchema/common/`, `company/` and `log/` files included. `DbCategorySettings.xml` registers
   the tables under their category, so the ordinary category loop builds them (Part 5). Northwind narrows this with
   `MaterializeOptions` to `common/` and `log/`, because it commits its own company definitions.
2. **`UseXxxBackend` runs the full seeder** (Part 5) before `app.Run()`, so the hosted startup checks read seeded tables.

Implementation to compare against: `apps/Polhem.Northwind/Polhem.Northwind.Backend/NorthwindBackend.cs`.

## Part 3 — Company context: even a single company signs in through the framework's `Login`

`Login` takes the company with the account and the password (`LoginArgs.CompanyId`), and the session belongs to that
company from the start: the framework checks the company, finds the account in the company's database (or, in a company
group, the account the head company granted to it, in the head company's database), snapshots the roles and the employee
context, and writes the company into the `st_session` seed. A session never changes company; to work in another, sign in again (ADR-012).

⛔ **Do not take the shortcut of "hard-code `ICompanyInfoService` + stamp `SessionInfo.CompanyId` inside an overridden
`Login`".** Northwind took it and removed it on 2026-08-28. It cost two silent wrong behaviours:

1. **Every company-keyed lookup stops working.** `CacheDataSourceProvider`'s `GetCompanyRolePermissions` /
   `GetDepartmentTree` / `GetCompanyAuditRules` all call `GetCompanyInfo` first, and that one goes through
   **`ICompanyRepository` (reads `st_company`)**, not the `ICompanyInfoService` you replaced.
   No row in `st_company` → always returns `null` → those mechanisms silently do nothing.
2. **Session rebuild loses the company, and the application cannot patch it.** The framework's sign-in writes the
   company into the `st_session` seed through `SessionCompanyBinder`, which an application does not reach. As soon as
   the cache is evicted or the server restarts, a session stamped by hand is rebuilt without a company, and every
   `CategoryId="company"` form throws `CompanyNotEnteredException`.

The correct approach costs less than the shortcut:

- **Seed the company and its accounts**, or let `db seed-admin --company <id>` write them with the Administrator role:
  `st_company` in common (do not miss `customize_id`; the customization layer depends on it), and
  the accounts in the company database's `st_user`, each with `sys_company_id` set to the company. The three XML
  columns of `st_company` (`number_formats_xml` / `cash_rounding_xml` / `allowed_currencies_xml`) are
  `DbType="Text"`; hand-written INSERTs must give `''` explicitly (MySQL's TEXT cannot have a DEFAULT).
- ⛔ **Also register `st_role` / `st_role_grant` / `st_user_role` and `st_employee`** (company category; sign-in works
  with them empty). Without them sign-in fails: it reads the account's roles and its linked employee, and
  `RolePermissionRepository` has **no** schema-probe guard (`AuditRuleRepository` does). The framework's default
  `DbCategorySettings.xml` registers every table; keep its entries.
- **Only for a company group** (accounts of a head company that also sign in to its other companies): an `st_tenant`
  row that names the head company, `st_company.tenant_id` on each company, and an `st_user_access` grant for each account
  and company. A single company needs none of these. Compare against `SeedTenant` in
  `NorthwindSchemaSeeder.Accounts.cs`.
- **On the client, sign in once with the company**: `SystemApiConnector.LoginAsync(companyId, userId, password)` +
  `ClientInfo.ApplyLoginResult(...)`. With a single company, fill the company in (or set the shells'
  `PolhemShellOptions.HideCompanyField` with `DefaultCompanyId`); no picker needed.
  ⚠️ **Re-fetch the connector**: `ClientInfo.ApplyLoginResult` discards the cached connector
  (it was built with the empty pre-login token). Reusing the local variable from before login gives
  "AccessToken is required or invalid".
- Every form is guarded: a form needs its `ProgramItem` with `Actions`, and a role granted its permission model (a
  form no model lists is its own model, id = ProgId), or every call to it is refused.

Implementation to compare against:
`apps/Polhem.Northwind/Polhem.Northwind.Backend/NorthwindSchemaSeeder.Accounts.cs` (`SeedCompany`, `SeedDemoUser`).

## Part 4 — Authentication: the framework's `st_user` sign-in

Northwind has no authentication code. The seeder writes its demo accounts into the company database's `st_user`
(owned by the company in `sys_company_id`, password hashed with
`PasswordHasher.HashPassword`, plus `time_zone` / `culture`, which the session reads), and `Login` runs the framework's
own `st_user` check. The reserved progId `System` is listed in `ProgramSettings.xml` without a `BusinessObject`, so it
resolves to the framework's `SystemBusinessObject`. Compare against `NorthwindCredentials.cs` and `SeedDemoUser` in
`NorthwindSchemaSeeder.Accounts.cs`.

Only when accounts live somewhere else: subclass `SystemBusinessObject`, override
`AuthenticateUser(LoginArgs, CompanyInfo)` to return the account's `st_user` row id in that company, and bind the
subclass to `System` with `ProgramItem.BusinessObject`. `Login` still binds the session to the company (Part 3); do
not stamp it inside the override.

## Part 5 — Seeder (create tables + seed data)

Compare against `NorthwindSchemaSeeder.cs`. Idempotent (tables are created or upgraded; each table is filled only
when empty).

- **Table creation is data-driven**: enumerate each category in `DbCategorySettings`,
  `new TableSchemaBuilder(category.Id, ...)` + `Execute(category.Id, tableName)` — `category.Id` is both the **target
  db** and the **TableSchema folder**. Framework tables go through the same loop: they are registered under `common` /
  `log` like any other table. **This makes "add a table = pure XML (TableSchema + one DbCategorySettings entry)" hold;
  the seeder needs no C# changes.**
- **Check the framework table registration at startup**: `VerifyCommonRegistration` compares the tables registered
  under `common` with the common TableSchemas the framework ships (`Defaults.ListEmbedded`) and fails startup on a gap.
  A hand-kept list once missed a table sign-in had started to need, and the only symptom was a generic API error at
  login.
- **Seed data goes into the company db** (business data): `dbAccessFactory.Create("company")`.
- **Relation seeding uses `sys_id`**: relation fields in the JSON hold the target `sys_id` (human-readable), and the
  seeder resolves it to `sys_rowid`. **Forward** (target already created) resolves inline; **Deferred** (circular,
  e.g. Department.manager↔Employee) does a second-pass UPDATE. Details use the same Forward mechanism
  (`sys_master_rowid` → master table sys_id, `product_rowid` → product sys_id); no special master-detail logic needed.
- **Copy SeedData to the output**: csproj
  `<Content Update="SeedData\**\*.json" CopyToOutputDirectory="PreserveNewest" />`.

## Part 6 — ProgramSettings is the registry, MenuSettings is the menu

Two definition files, with different readers:

1. **`Define/ProgramSettings.xml` — the server-side type registry.** A flat `<Items>` list of `<ProgramItem>`:
   `Actions` declares the actions the form offers (without it every call is refused);
   `BusinessObject="Ns.Type, Asm"` → `ProgramSettingsBoTypeResolver` (the default `IBoTypeResolver`) loads the custom
   `FormBusinessObject`; `Repository` binds a `DataFormRepository` subclass the same way. Empty or absent → framework
   default (pure definition CRUD). A name that is present but will not load throws. Remote `GetDefine` refuses this
   type (`SystemBusinessObject.GetDefine` serves remote callers an allow-list of client-side types only).
2. **`Define/MenuSettings.xml` — the navigation menu**, read by the client through
   `ClientDefineAccess.GetMenuSettingsAsync()`: `<MenuFolder>` groups (nesting allowed) of `<MenuEntry Id="..."
   ProgId="...">`, with `Order`, `Caption` and a design-time `Visible` switch (not a permission). `Id` is unique across
   the tree and independent of `ProgId`.

The full description is `docs/en/definitions/definition-files-overview.md` § 4 and § 4b; compare against
`apps/Polhem.Northwind/Define/ProgramSettings.xml` and `MenuSettings.xml`.

---

## Hard rules

1. **The Server must not `ProjectReference Polhem.Api.Client`**. The backend is the backend, the client is the client.
   The only temptation is the in-process client bridge (a `PolhemApiClient.CreateLocal` over the host's `IServiceProvider`)
   — remote heads go over HTTP and do not need it; delete it.
2. **CategoryId ∈ {common, company, log}**, business data = company (Part 1).
3. **TableSchema folder name = CategoryId**.
4. **The slnx does not list `Define/` files**: they are runtime data and go stale; the server reads the whole directory
   via `PathOptions.DefinePath`.
5. **If you do override a service, register it after `AddPolhemFramework`** (the later registration wins). Northwind
   overrides none; do not replace `ICompanyInfoService` to skip the company check of `Login` (Part 3).
6. **Mark computed / server-derived fields `FormField.ReadOnly="true"`** (e.g. an amount computed by the BO) — when the
   FormLayout is generated this carries over to `LayoutField.ReadOnly`, so there is no need to mark it again in the
   layout. **The FormLayout itself must still be written to a file** (it is not generated automatically at runtime).

## Pitfalls (hit repeatedly)

- **Port in use**: before re-running the server, `lsof -ti :<port> | xargs kill -9`; if the old instance is not
  stopped you get `address already in use`, yet the new instance's seeder may already have run (the seeder runs before
  `app.Run()`) — do not misread it.
- **Schema changes reach an existing database**: `TableSchemaBuilder.Execute` compares and upgrades the table, so an
  added column needs only a restart of a host whose seeder builds its tables, or `db upgrade`. A narrowing is refused
  unless `UpgradeOptions.AllowColumnNarrowing` is set. Delete `*.db` only to seed again from scratch. `.db` should be
  gitignored.
- **apps/ is not in CI**: `build-ci.yml` builds and tests only `Polhem.slnx`, which does not include `apps/`. Backend
  correctness relies on a local build + `demo-smoke`; when you change low-level src, CI still builds src+tests.
- **Avalonia UI self-testing is handed to the user**: computer-use's `request_access` does not recognize a bare
  dotnet process running Avalonia (it must be wrapped in a .app); once it compiles, hand it to the user to test.
- **The symptoms of wrong company wiring are unmistakable**: every form reports `CompanyNotEntered` (the session has no
  CompanyId) or the db cannot be resolved — check Part 3 first; it is not a form problem.

## Completion checks

- [ ] `dotnet build` (including front-end heads) is fully green
- [ ] Delete the db and re-run: the seeder creates every table (company + framework), seeding has no errors, and the
      server prints `Now listening`
- [ ] The Server csproj has no `Polhem.Api.Client`
- [ ] Every business FormSchema has `CategoryId="company"`, TableSchema is in the `company/` folder, and
      DbCategorySettings has the matching category
- [ ] Every form has a FormLayout and a `MenuEntry` in `MenuSettings.xml`
- [ ] Form CRUD works after login (company routing works) — hand to the user to self-test, or use `demo-smoke`
