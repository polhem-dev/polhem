# Changelog

[繁體中文](CHANGELOG.zh-TW.md)

Notable changes to the Polhem packages, a few lines per version. Each version links to its release notes under
[`docs/en/changelogs/`](docs/en/changelogs/), which describe every change in full and, for each breaking change, who
it affects and how to migrate. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

> **1.x minor versions may contain breaking changes**, marked **Breaking:** here and described with their migration
> steps in the version's release notes. Patch versions do not. Versions follow [Semantic Versioning](https://semver.org/)
> from 2.0.0. Reference the packages with a range that stays within one minor version, for example `[1.6,1.7)`, rather
> than `1.*`. The policy and its reasons are in [ADR-052](maintainers/adr/adr-052-breaking-changes-in-1-x-minors.md).

## [Unreleased]

Details and migration steps: [docs/en/changelogs/1.17.0.md](docs/en/changelogs/1.17.0.md)

- **Breaking:** The packages move to Polhem.JsonRpc 1.4.0: an application that references its packages itself moves with them, the ProgId `rpc` can no longer be called, and `HttpTransport` ignores an `Accept` header set on its `HttpClient`.
- **Breaking:** `SystemSettings.xml` no longer names the master key source; the host supplies an `IMasterKeyProvider` (default: the `POLHEM_MASTER_KEY` variable), and a file that still has `MasterKeySource` fails to load.
- **Breaking:** The permission models are stored through `IDefineStorage`: with `DbDefineStorage` they are read from `st_define` instead of `PermissionModels.xml`, and `PermissionModelsCache` takes an `IDefineStorage`.
- **Breaking:** Every form is guarded through its permission model: a form without one is refused until its implicit model is granted, a ProgId that `ProgramSettings` does not register with its `Actions` is refused, `ScopeResolver` takes an `IPermissionModelService`, and POLHEM1008 is removed.
- **Breaking:** `FormSchema.PermissionModelId` is removed: a form joins a model as one of its `Members` in `PermissionModels.xml`, and a definition that still carries the attribute falls to the form's implicit model.
- **Breaking:** Front ends offer a form's commands from `ProgramCapabilities`, the actions per function that `Login` now returns: `IElementCapabilityResolver.Can` becomes `CanPerform`, and `SessionCompanyBinder` takes an `IPermissionModelService`.
- **Breaking:** `System.Login` and `System.CreateSession` take the company and bind the session to it for its lifetime; `EnterCompany`, `LeaveCompany` and `ClientInfo.ApplyEnterCompanyResult` are removed, and the login tracker keys on the company and the login id.
- **Breaking:** `System.Login` refuses a login id that differs from the stored one by more than letter case, such as a trailing space, even when the database matches the two; the login lockout counted such spellings separately.
- **Breaking:** The login lockout counts password checks still under way, so requests sent at the same time cannot exceed its limit; `ILoginAttemptTracker` gains `TryBeginAttempt` and `EndAttempt`, and a limit of 1 locks on the first failure.
- **Breaking:** Accounts live in each company database's `st_user`, owned by a company and granted to others through `st_user_access`; the common `st_user` and `st_user_company` are gone, and an existing database is rebuilt rather than migrated.
- **Breaking:** The deployment administrator flag is removed: `SetDeploymentAdmin`, `db seed-admin --no-deployment-admin` and `IUserRepository` go, and deployment authorization belongs to operator accounts instead.
- **Breaking (wire):** `LoginRequest` and `CreateSessionRequest` carry `companyId`, `LoginResponse` carries the company and capabilities, and the `EnterCompany`, `LeaveCompany` and `SetDeploymentAdmin` messages are removed.
- **Breaking:** `st_user_role`, `st_user_query` and `st_user_query_default` name users by row id (`user_rowid`) instead of login id; `UserRoleRow`, `UserQueryOwner`, `CompanyRolePermissions.GetUserRoleIds` and `IUserQueryRepository` follow, and existing rows are deleted before the upgrade.
- **Breaking:** Deployment operators have accounts of their own in common `st_operator`, sign in with `OperatorLogin` and belong to no company; `ICacheDataSourceProvider`, `ICacheContainer`, `ISessionRepository` and `ISystemBusinessObject` gain members, and `AccessTokenValidator` and `DeploymentAuthorizationService` take an `IOperatorInfoService`.
- Hosts manage operator accounts with `db operator add|disable|reset`, the Blazor shell signs operators in at `/operator/sign-in` and the Avalonia shell with `--operator`, and `SystemApiConnector` gains `OperatorLoginAsync` and `ChangeOperatorPasswordAsync`.
- **Breaking:** The operator console in both shells manages the API keys, reads the sign-ins and anomalies of every company, and changes the operator's password; `IAuditLogRepository`, `ICompanyRepository` and `IOperatorRepository` gain or change members.
- **Breaking:** A method declared `Authenticated` needs a live access token in process as well; an in-process call skips only the protection level and `LocalOnly`, and `AddOperator`, `DisableOperator` and `ResetOperatorPassword` become `Authenticated`.
- **Breaking:** An in-process call that manages API keys or operator accounts, saves definitions or plugin bindings, reads server-side definitions, or upgrades or tests a database needs an operator session; a company session is refused.
- **Breaking:** `System.CreateSession` issues a session only for the accounts the host lists in `Polhem:ServiceSessions`, none by default, and refuses a call that carries an access token.
- **Breaking:** A form save converts each value to the type its field declares, and refuses one that cannot be read as that type with `-32602 InvalidParams` naming the field; `DataFormRepository.Save` checks the same.
- **Breaking:** A form save refuses a detail row that names no master record of the payload, and one added to a master the same save deletes.
- Signing a company account out of the Blazor shell ends its session on the server, so the access token is refused from then on instead of at its expiry, and the sign-in log, where enabled, records the sign-out.
- A session ended on one server is refused by every other server after its next cache-notify poll; `st_session` gains two columns, `ISessionRepository` and `ISessionInfoService` gain members, and several servers must keep cache-notify on.
- The Avalonia and Blazor shells prefill the company last signed in to, and `PolhemShellOptions.HideCompanyField` hides the field and signs in to `DefaultCompanyId`.
- `db seed-admin` gives the administrator an `Administrator` role holding every action of every permission model, and running it again grants the forms registered since.
- Permission models list their functions as members, a company can keep its own models in its database, and `ProgramItem.Actions` declares the actions each function offers.
- A company maintains its permission models in the framework's `PermissionModel` form, which checks each save and clears the company's permission snapshot.
- A company maintains its roles, their grants and their users in the framework's `Role` form; `db upgrade` links the grants and user roles of an existing database to their role.
- **Breaking:** The ProgId `User` is reserved for the framework's account form, where a company maintains its accounts and resets their passwords; users change their own with `System.ChangePassword`, and `ICompanyUserRepository`, `ISessionRepository` and `IEmployeeRepository` gain or change members.
- The framework's `Employee` form links an employee to a login account, and a save refuses an account of another company or one already linked.
- The Blazor and Avalonia front ends reset an account's password from the `User` form, ask for one when an account is added, and let users change their own from the menu under their name.
- New analyzer rules check the permission definitions: POLHEM1009 reports a leftover `PermissionModelId`, and POLHEM2009 to POLHEM2011 a model member that is not registered, a ProgId in two models, and a function whose model does not cover its `Actions`.
- A backend host can read `SystemSettings` and `DatabaseSettings` from `st_define` in its common database, named in its `Polhem:CommonDatabase` configuration, so several hosts share one copy; `polhem-db import` puts a definition folder there, and the other `polhem-db` commands read it.
- Business objects do not publish streaming methods: `PolhemMethodPolicy` admits only methods that take one parameter.
- The Fluent UI package keeps a date typed over a slow link instead of overwriting it with an earlier state.
- The Blazor packages require ASP.NET Core Components 10.0.16, which fixes CVE-2026-136568 in `Microsoft.Extensions.Validation`.
- A form workbook import reports an invalid List items or Relation mappings cell and stops, instead of dropping part of the cell.
- On SQLite, `DbAccess` reports 0 affected rows for a statement that changed none, such as DDL, instead of the count of an earlier statement on the same connection.
- On PostgreSQL, a `date` column reads as `DateTime`, as on the other databases, instead of the `DateOnly` Npgsql 10 returns; a form with a `Date` field failed to load over MessagePack.
- A form save stores a `Currency` value with all four decimals: it failed on Oracle, and PostgreSQL rounded the value to two decimals without an error.
- Avalonia 12.2.2 and Semi.Avalonia 12.2.0.
- The iOS head of the `polhem-avalonia` template declares the UIKit scene manifest that the iOS 27 SDK requires.

## [1.16.0] - 2026-11-20

Details and migration steps: [docs/en/changelogs/1.16.0.md](docs/en/changelogs/1.16.0.md)

- **Breaking:** Reference `Guid` columns default to the empty GUID instead of a generated one; the next upgrade changes existing columns, and the 1.15.0 tools then refuse the database.
- **Breaking:** Only `%` is a wildcard in `Contains`, `StartsWith` and `EndsWith`; `_` matches itself.
- **Breaking:** A save that totals or before-save rules read must hold one record and only that record's rows, with the master row and unchanged row ids.
- **Breaking:** UI types only the framework's UI packages use are internal or removed, and the object tree command and drag-and-drop types move to `Polhem.UI.Core.Trees`.
- **Breaking:** Public members that ended in optional parameters take a parameter object or overloads, and an expression function describes its parameters with `ExpressionParameter`.
- **Breaking:** `Polhem.AI.Claude` sends medium effort by default.
- A form's list takes query conditions in a side pane, with chips, saved queries and "Me", on Avalonia, MudBlazor and Fluent UI.
- Expressions gain business helper functions and conditional detail aggregates, and an allowlist checks expressions from untrusted authors.
- `Polhem.Definition.Drafting` writes form rules from plain language, and DefineEditor edits rules in a dialog with an AI assistant.
- Avalonia 12.1.6, MudBlazor 9.14.0 and Fluent UI Blazor 5.1.0.

## [1.15.0] - 2026-11-16

Details and migration steps: [docs/en/changelogs/1.15.0.md](docs/en/changelogs/1.15.0.md)

- **Breaking:** The table upgrade takes a table its upgrade record calls current as unchanged without reading the database; `db upgrade --full-compare` compares every table.
- **Breaking:** A table rebuild that would lose an index only the database has, or a column of a type the framework does not map, is refused and leaves the table as it was.
- **Breaking:** On SQLite and Oracle a `Date` column defaults to midnight of the UTC day, and the next upgrade moves existing columns to it, on SQLite by rebuilding their tables.
- **Breaking:** Two language files or folders whose names differ only in case are an error; otherwise a language file is found whatever case the request names it in.
- The table upgrade records each table in `st_table_upgrade`, and a tool of an older schema format no longer changes a database a newer one upgraded.
- `db upgrade` reports which tables their record decided, and a previous upgrade that failed or did not finish.
- A table rebuild keeps AutoIncrement numbers and a renamed column's values, and an upgrade no longer repeats itself on SQL Server, MySQL, Oracle and SQLite.
- A master field's expression can add up its detail rows with `Sum`, `Count`, `Min` and `Max`, on save and live in the Avalonia and Blazor heads.
- A generated form layout gives a multi-line field the whole row.
- DefineEditor's drafting conversation shows each step Claude takes and asks its questions as cards the user answers with a click.

## [1.14.0] - 2026-11-14

Details and migration steps: [docs/en/changelogs/1.14.0.md](docs/en/changelogs/1.14.0.md)

- **Breaking:** A relation field whose type differs from its source field is a build error (POLHEM2008).
- **Breaking:** A host built with `AddPolhemBackend` that leaves `|DataDirectory|` unset opens its SQLite files next to its definition folder.
- DefineEditor drafts a form from a PDF, a Word document or photos in a conversation with Claude, through the new `Polhem.Definition.Drafting` and `Polhem.AI.Claude` packages.
- A `DateOnly` filter value matches dates on SQLite and Oracle.
- `polhem-db` and DefineEditor's database upgrade accept SQLite paths under `|DataDirectory|`.

## [1.13.0] - 2026-11-13

Details and migration steps: [docs/en/changelogs/1.13.0.md](docs/en/changelogs/1.13.0.md)

- **Breaking:** Several companies can share one company database: every company table gets `sys_company_id`, and the repositories, their hand-written SQL and the framework's company queries are bound to the session's company, read once per request.
- **Breaking:** The server refuses more by default: JSON-RPC batches, an over-long sign-in, an in-process call with an expired session, a time of day that is not one, and changes to departments and employees without a permission grant.
- **Breaking:** `FormDataObject`, `IFieldEditor` and `GridEditMode`, which both heads use, move to `Polhem.UI.Core`, and the number format, list state and registration types move to namespaces of their own.
- **Breaking:** The public surface narrows: members only the framework used are internal or removed, authorization results and several maps can no longer be replaced, and `ICompanyRepository` gains `GetCompanyDatabases`.
- **Breaking:** Two Blazor grid types change shape: `GridControlBase` disposes asynchronously and `GridEditorCell` takes its row and column.
- **Breaking:** A failed `DbAccess` batch rethrows its original exception instead of an `InvalidOperationException`.
- **Breaking (wire):** Over the JSON body codec, a `DateTime` arrives as the same UTC instant MessagePack delivers, marked with `Z`.
- The JSON body codec and the Plain format read back what MessagePack does, Binary and read-only columns included, and a string filter value is read as the type of its field.
- The framework packages depend on one exact version of the `Polhem.JsonRpc` packages, which an application referencing `Polhem.JsonRpc.AspNetCore` uses too.
- Auditing and data access are sturdier: an over-long or malformed audit value no longer loses its batch, and every `DbAccess` entry point records anomalies.
- The Avalonia and Blazor heads render less and share more: a grid commit or card selection renders only what changed, grids release their subscriptions, an Avalonia detail grid scrolls its own rows, and the rules both heads repeated live once.
- `PolhemAccessTokenProvider` is obsolete and planned for removal in 2.0.

## [1.12.1] - 2026-11-06

Details: [docs/en/changelogs/1.12.1.md](docs/en/changelogs/1.12.1.md)

- DefineEditor can show the FormLayout preview's Blazor page inside the editor, in a web view drawn by the system's web engine, beside the browser preview.
- DefineEditor's FormLayout editor shows its layout and preview options as icon toggles.
- In the Blazor packages, Enter in a grid cell's editor writes the value and closes the editor, as in the Avalonia grid.
- A click made while a Blazor grid cell opens its editor no longer loses what was typed.
- In the Blazor packages, an editable date shows in the user's culture, as it does read-only.
- A read-only Blazor editor keeps only its underline, lined up with an editable neighbour in MudBlazor.
- MudBlazor pages scroll in a host that also references Fluent UI.
- The Fluent UI package draws the lookup and grid commands as icon buttons, right-aligns the numeric editor, shows no vertical scrollbar over grid rows that fit, and lets columns without a width share the grid's width.
- Avalonia grids center text cells and right-align numeric columns, and Avalonia's lookup button and date pickers have accessible names.
- The Avalonia browser head of the `polhem-avalonia` template accepts input methods such as Boshiamy; an existing project copies `ime-input-bridge.js` and `main.js` from a new one.
- A relation field three relations away, such as an employee's supervisor read through the employee's department, is read back after a save and in lists instead of failing with "Field mapping … is null".
- Syncing a form lists a new foreign key by its related name instead of the row id, which a list cannot show.
- A generated FormLayout makes relation fields read-only, in the master section and in detail grids.
- A number field without a format shows a value read from the database as it shows the same value typed, without the trailing zeros of the column's scale (`0`, not `0.0000`), in every UI head.
- In DefineEditor's relation dialog, a lookup-only row whose source is a relation field of the related form stays a relation field instead of becoming a stored field.

## [1.12.0] - 2026-11-03

Details and migration steps: [docs/en/changelogs/1.12.0.md](docs/en/changelogs/1.12.0.md)

- **Breaking:** The Blazor controls move to a new package on MudBlazor, `Polhem.Web.Blazor.Mud`, and the HTML controls and `polhem.css` are removed. `Polhem.Web.Blazor.Server` is now only the host. See the migration steps.
- **Breaking:** The Blazor head splits into `Polhem.Web.Blazor` and `Polhem.Web.Blazor.Server`. `FormDataObject`, `FieldEditorBase`, `FormScope` and related types change namespace, and `CircuitUserContext` becomes `BlazorUserContext`.
- A second UI package, `Polhem.Web.Blazor.Fluent`, renders the same pages with Fluent UI Blazor.
- `Polhem.Templates` has a template for every front end: Blazor Server and Blazor WebAssembly, each on MudBlazor or on Fluent UI, beside Avalonia.
- The Blazor and Avalonia shells can show links on the sign-in screen (`SignInLinks`), and the Blazor Server language switch keeps an application mounted under a path base on its own pages.
- A new host package, `Polhem.Web.Blazor.Wasm`, runs the Blazor head in the browser with `Polhem.Web.Blazor.Mud`. `Polhem.Web.Blazor` gains `AddPolhemBlazorClient`, the registrations the host packages share.
- On a narrow screen, Avalonia's `ListView` and the MudBlazor `FormPage` read the next page as the user scrolls through the cards, up to 5000 rows on Avalonia and 1000 on Blazor.
- Clicking a list column header in Avalonia's `ListView` or Blazor Server's `FormPage` sorts every row on the server, not only the page on screen.
- The MudBlazor `FormPage` list filters by column from its headers, on the server.
- On a wide screen, the columns of the MudBlazor `GridControl` can be resized and reordered with a mouse.
- A lookup with more candidates than it lists says so and asks for a keyword, in Avalonia and Blazor Server.
- Avalonia's `ListView` and Blazor Server's `FormPage` show a form's rows a page at a time, with page buttons and a choice of rows per page, so rows beyond
  the server's page limit are no longer left out silently.
- `GetLookup` orders candidates by the first lookup field instead of `sys_no`. A paged `GetList` adds a unique column to
  a sort that lacks one, so rows no longer repeat or go missing across pages, and a page too large to compute returns
  no rows instead of failing or returning the wrong rows.
- On a read-only record, Blazor Server's `FormPage` and Avalonia's `FormView` open the record a relation field or a
  detail grid's relation cell points at in a dialog when the user double-clicks it and may read the related form.
- Avalonia's `FormView` tints a message the user can act on (a missing required field, a validation message, a record
  they may not open) as a warning instead of an error; failures keep the error tint.
- Avalonia's `ListView` and Blazor Server's `FormPage` ask for confirmation before deleting a record. Set
  `ConfirmDelete` to `false` to turn it off.

## [1.11.0] - 2026-10-28

Details and migration steps: [docs/en/changelogs/1.11.0.md](docs/en/changelogs/1.11.0.md)

- A new template, `polhem-blazor-server`, creates one Blazor Server site that runs the backend in its own process and
  serves the Polhem shell.
- `Polhem.Hosting` gains `AddPolhemBackend`, which brings the backend up from the `Define` folder in one call on an
  `IHostApplicationBuilder`; the `polhem-avalonia` server uses it.
- The templates' names, descriptions and options are translated into Traditional Chinese, shown by
  `dotnet new` and the C# Dev Kit in that language.
- `Polhem.Web.Blazor.Server` gains a ready-made shell (`PolhemShellLayout`, configured with `AddPolhemShell`): sign-in
  and company, top bar, the server's menu, a collapsible menu on a narrow screen and an English / Traditional Chinese
  switch, the counterpart of `Polhem.UI.Avalonia.Shell`. Until the menu holds a form, the root page and the menu say
  so. The package also ships an optional default stylesheet, `polhem.css`.
- The framework's default `Department` and `Employee` forms list their number, name and related name; their lists
  showed no columns before. Picking a department in the default Employee form no longer fails. An application whose
  `Define` folder already holds the two schemas keeps the old ones: update them by hand or delete them to have them
  written again.
- A `LayoutField`'s `RowSpan` and `ColumnSpan` now reach the form on every front end; the copy of the layout the forms
  render had reset both to 1.
- In Avalonia forms and the DefineEditor preview, the fields after a field spanning several rows start below it instead
  of overlapping it.
- DefineEditor previews a form layout in the web browser as well, drawn by the Blazor Server components, with unsaved
  edits following along; the editor now needs the ASP.NET Core runtime.
- Importing a workbook into a `Define` folder that has no `DbCategorySettings.xml` yet starts the file from the
  framework's defaults, so the framework tables stay registered; the build reported POLHEM2001 for the default forms
  when the import ran before the database was first initialized.

## [1.10.0] - 2026-10-27

Details and migration steps: [docs/en/changelogs/1.10.0.md](docs/en/changelogs/1.10.0.md)

- **Breaking:** `Polhem.Web.Blazor.Server` replaces `DynamicForm` with `FormLayoutPresenter`.
- **Breaking:** `IExpressionEvaluator` gains `Validate`, which parses an expression against variable types without
  evaluating it; an evaluator implemented outside the framework has to implement it.
- **Breaking:** `Polhem.Web.Blazor.Server`'s `FormPage` shows the list and the record one at a time, switched by View,
  New, Edit, Save, Cancel and Back as in the Avalonia views, and shows a failed action as a notice instead of
  replacing the form with the error.
- **Breaking:** `FormField.LookupProgId` and `FormField.LookupFieldMappings` are removed. A lookup opens
  `RelationProgId` and writes back `RelationFieldMappings`; definitions that still carry the two are read without them.
- `FieldMapping.LookupOnly` marks a relation mapping that a lookup selection writes back but the query join does not
  read, so a selection can carry extra values along, such as an employee's department into a leave request.
- A field marked `FormField.ValueChangeCallback` calls its form's new `FormBusinessObject.FieldValueChange` when the
  user changes it, and both the Avalonia and the Blazor head write the values the server returns into the row.
- `Polhem.Web.Blazor.Server` gains field editors with the same names, contract and behavior as those of
  `Polhem.UI.Avalonia`, and `FormPage` now follows the form mode and each field's `AllowEditModes`.
- `Polhem.Web.Blazor.Server` gains the lookup flow: `ButtonEdit`, `LookupDialog` and `LookupPanel`.
- `Polhem.Web.Blazor.Server` recomputes computed fields live through the new `FormLiveComputation`, and its
  `FormDataObject` gains new-row defaults, row events and buffered row edit sessions.
- `Polhem.Web.Blazor.Server` renders detail tables: `GridControl` (in-cell or edit-form editing), `RowEditPanel`
  and `RowEditDialog`, shown by `FormLayoutPresenter` and `FormPage`, which also previews numbers with the
  company, currency and unit rounding context.
- `Polhem.Web.Blazor.Server`'s `FormPage` reloads when its `ProgId` changes, opens the rows a real backend lists,
  and hides commands and degrades sensitive fields by the capabilities on the new per-circuit `CircuitUserContext`.
- The Northwind demo gains a Blazor Server head that runs its backend in process, an order line that calls back for
  the product's price, and a read-only account for its new Order permission model.
- `Polhem.Web.Blazor.Server`'s `FormPage` switches to a compact layout (one master column, detail rows edited in a
  form) on a narrow viewport, measured in the browser by the new `CompactViewportObserver`.
- Live computation no longer stops silently: when an expression cannot be evaluated, the Avalonia `FormView` and the
  Blazor `FormPage` name the field and the reason, and the cause is exposed as `LiveComputationDegradation`.
- `Polhem.UI.Core` gains the field rules both heads share: `FieldEditRules`, `FieldValueFormatter`,
  `NumericFieldFormat`, `DateTimeFieldFormat`, `LookupFieldRules`, `LookupDisplay`, `GridCellFormatter`, `FieldCaptionRules` and
  the live computation engine `FormLiveComputationEngine`.
- DefineEditor lists the FormSchema expressions that would fail at run time, such as `amount * 1.05` on a decimal
  field, when it validates or saves a form, through the new `FormExpressionCalculator.ValidateExpressions`.

- DefineEditor sets up a stored field's relation in a dialog: the related form comes from the solution's
  `ProgramSettings`, each of its master fields maps to a destination that is added to the table when it is missing and
  can be marked `LookupOnly` or `ValueChangeCallback`, and before applying the dialog lists what the result would
  break.
- DefineEditor adds and deletes a FormSchema's rules from its tree.
- Syncing a form that already has `zh-TW` texts gives every new field a caption key to translate, relation fields
  included.
- DefineEditor names each recent solution after its own folder, shows where it is, dims one whose folder is gone, and
  lets each be removed.
- DefineEditor's **Databases** view is renamed **Table Schemas**, and on macOS its title bar carries a sidebar toggle.
- `Polhem.UI.Avalonia`'s form and list views show a refused save or a rule message in a dismissible bar, move the
  cursor to the first empty required field, and mark a caption required from the FormSchema as well as from the layout.
- `GridControl`'s in-cell text editing replaces the value: the text is selected when a cell enters editing, a key
  pressed on a selected cell starts the edit from that character, F2 keeps the caret at the end, and Escape abandons
  the edit.
- `Polhem.UI.Avalonia.Shell` keeps its content above the on-screen keyboard on phones and scrolls the focused editor
  back into view.
- `PropertyGridControl.ValueEditorProvider` gives a text or suggestion row a button that opens an editor the host
  supplies, as `CollectionEditorProvider` does for a collection.
- `ListItem.Text` returns the item's value when no text is set, so a drop-down shows the value instead of a blank
  option.
- The `polhem-avalonia` template's **Server + Browser** launch configuration starts the browser client as well, not
  only the server.

## [1.9.0] - 2026-10-23

Details and migration steps: [docs/en/changelogs/1.9.0.md](docs/en/changelogs/1.9.0.md)

- DefineEditor syncs a FormSchema's new fields into its TableSchemas and FormLayout and upgrades only that form's
  tables, through the new `FormLayoutGenerator.Merge`, which the form workbook import can use too.
- DefineEditor's FormLayout editor can show the property grid, the preview or both, with a properties dialog when the
  grid is hidden, and **View › Toggle Side Bar** (⌘B) collapses the sidebar.
- On iOS and Android, `Polhem.UI.Avalonia.Shell` shows one form at a time with a menu that closes after a pick, and
  the new `ShellOptions.DefaultThemeVariant` sets the starting theme; new template projects and Northwind start dark.
- The shell's menu and tab close icons draw on the browser head, and menu entries and tree rows selected through
  accessibility now open and follow (`TreeViewExtensions.KeepSelectionSingle`).

## [1.8.0] - 2026-10-22

Details and migration steps: [docs/en/changelogs/1.8.0.md](docs/en/changelogs/1.8.0.md)

- A form can be described in an Excel workbook and imported as the definition files of a runnable form, with
  `dotnet polhem forms` or DefineEditor, whose wizard imports several workbooks in a row and upgrades each form's tables.
- The new template package `Polhem.Templates` creates an application with `dotnet new polhem-avalonia`: a server, an
  Avalonia desktop client (browser, iOS and Android clients on request), a definition folder, the tools, and VS Code
  tasks that initialize the database, open DefineEditor and start everything at once.
- The new package `Polhem.UI.Avalonia.Shell` is a ready-made Avalonia front end for every head: connect, sign in, open
  the server's forms, and sign out to see changed definitions; `Polhem.UI.Avalonia` gains `VisualStudioTheme`.
- DefineEditor ships as the dotnet tool `Polhem.DefineEditor`, and the new dotnet tool `Polhem.DbManager` runs the `db`
  commands against a definition folder without a project; `db check` and `db upgrade --table <name>` are new.
- DefineEditor previews the FormLayout being edited (through the new `FormLayoutPresenter`), shows the CREATE TABLE
  statement of a TableSchema, switches its sidebar between files, programs and tables, and takes VS Code's colours.
- A generated detail TableSchema indexes `sys_master_rowid` (`fk_{0}_master`), as the hand-written ones do.

## [1.7.0] - 2026-10-16

Details and migration steps: [docs/en/changelogs/1.7.0.md](docs/en/changelogs/1.7.0.md)

- **Breaking:** Front ends no longer reference the API client: `ClientInfo` and the endpoint storage move to the new
  `Polhem.UI.ApiBridge` package, and the form views take their connector and definitions through `UIServices`.
- **Breaking:** The server side of `Polhem.Api.Core` (dispatch, authorization, access control) moves to the new
  `Polhem.Api.Server` package; the wire does not change.
- **Breaking:** `FileHashValidator` and `IDisplayName` are removed.
- `FormView` and `ListView` run without a Polhem backend, on a schema, layout and connector the host supplies.

## [1.6.0] - 2026-10-11

Details and migration steps: [docs/en/changelogs/1.6.0.md](docs/en/changelogs/1.6.0.md)

- **Breaking:** `Polhem.Api.Client` has one entry point, `PolhemApiClient`, which owns the connection and the signed-in identity and hands out the connectors.
- **Breaking:** `ApiClientInfo` and the ambient `ApiSessionContext` are removed, and their settings move to `PolhemApiClient`, `ClientInfo` and `ApiSessionCredentials`.
- **Breaking:** Blazor Server injects a `PolhemApiClient` per circuit in place of `PolhemApiConnectorFactory`, and `FormPage` calls as whoever signed in on it.
- **Breaking:** A connector calls with its client's current sign-in, the reachability check no longer sends the API key, and `ClientInfo.ApplyLoginResult` always discards the cached definitions.
- From this version a 1.x minor version may contain breaking changes ([ADR-052](maintainers/adr/adr-052-breaking-changes-in-1-x-minors.md)), so reference the packages with a range within one minor version, such as `[1.6,1.7)`; the wire is unchanged from 1.5.0.
- One process can call several servers, each through a `PolhemApiClient` with its own endpoint, API key and identity.

## [1.5.0] - 2026-10-09

Details and migration steps: [docs/en/changelogs/1.5.0.md](docs/en/changelogs/1.5.0.md)

- **Breaking:** In-process form reads on SQLite, MySQL and Oracle return numeric and boolean columns in the type the FormSchema declares, and an AutoIncrement value above `int.MaxValue` now fails them as it already failed on the wire.
- Form reads no longer drop the fractional part of SQLite decimals, and their JSON responses now decode in clients that decode each cell by its column type, such as polhem-connector-js ([#99](https://github.com/polhem-dev/polhem/issues/99)).
- `DbCommandSpec.ColumnTypes` declares the CLR type each named result column of a `DataTable` command is built with.

## [1.4.0] - 2026-10-08

Details and migration steps: [docs/en/changelogs/1.4.0.md](docs/en/changelogs/1.4.0.md)

- **Breaking:** Projects that reference the Polhem packages need the .NET SDK 10.0.400 or later, because the analyzers in `Polhem.Definition` move to Microsoft.CodeAnalysis 5.9.
- **Breaking:** `PayloadFormat` in `Polhem.Api.Core.Messages`, `Gzip` and `JsonRpcException`, left without a job by the move to Polhem.JsonRpc, are removed.
- **Breaking:** `[TreeNode]` and `[TreeNodeIgnore]` move from `Polhem.Core` to `Polhem.Definition`, and `DatabaseItem` is labelled by its `Id` instead of its `DbName`.
- `ObjectTreeBuilder` and `ObjectTreeView` build and show a tree of an object graph, with commands and drag-and-drop reordering.
- `PropertyGridControl` and `CollectionEditDialog` edit an object through its ComponentModel annotations, and DefineEditor now uses them and the object trees.
- With Avalonia 12.1, the signed-in user's culture no longer reverts to the operating system's.

## [1.3.1] - 2026-10-05

Details and migration steps: [docs/en/changelogs/1.3.1.md](docs/en/changelogs/1.3.1.md)

- **Breaking:** When an Encoded or Encrypted call is answered without a result, which only a server that is not Polhem does, `ApiConnector` throws `InvalidPayloadException` instead of `InvalidOperationException`.
- `ApiConnector` seals its calls through `PayloadConnector` from the new `Polhem.JsonRpc.Payload.Client` package, which requires Polhem.JsonRpc 1.2.0 or later; the wire is the one of 1.3.0.
- The documentation says what a shared API key (`StaticApiEncryptionKeyProvider`) leaves open: a captured call can be replayed in another session.

## [1.3.0] - 2026-10-05

Details and migration steps: [docs/en/changelogs/1.3.0.md](docs/en/changelogs/1.3.0.md)

- **Breaking (wire):** Polhem now runs on Polhem.JsonRpc 1.1, which binds each Encrypted payload to its method and direction and answers a result in its request's format, so the server and every remote client (including polhem-connector-js builds) must upgrade together.
- **Breaking:** The packages require Polhem.JsonRpc 1.1.1 or later, and a server does not start beside `Polhem.JsonRpc.AspNetCore` 1.0 or other code compiled against `Polhem.JsonRpc.Server` 1.0.
- **Breaking (wire):** While `RequireFrame` is on, methods that declare `ReplayProtection = UniqueSequence`, among them `Save` and `Delete`, refuse remote Plain and Encoded calls.
- **Breaking (wire):** A request with no value to bind is answered `-32602 Invalid params` before the method runs.
- **Breaking (wire):** A missing definition throws the new `DefinitionNotFoundException`, which a remote caller receives as a user message (`-32099`).
- Connecting to a remote endpoint no longer sends an HTTP `HEAD` request before the ping.

## [1.2.0] - 2026-10-03

Details and migration steps: [docs/en/changelogs/1.2.0.md](docs/en/changelogs/1.2.0.md)

- **Breaking (wire):** Error responses follow JSON-RPC 2.0 (an internal error is -32603, responses carry no `method` member, a malformed method name is `MethodNotFound`), so a non-.NET client such as polhem-connector-js has to move with the server.
- **Breaking:** JSON-RPC runs on the `Polhem.JsonRpc` packages: `Polhem.Api.AspNetCore`, `ApiServiceController`, `IJsonRpcProvider`, `ApiServiceOptions` and the payload types of `Polhem.Api.Core` are removed, a second exception to semantic versioning within 1.x ([ADR-049](maintainers/adr/adr-049-jsonrpc-packages-in-1-2.md)).
- **Breaking:** A rejected API key or `Authorization` header is answered with HTTP 200 and a JSON-RPC error instead of 401, and a payload envelope with an unknown `format` is refused.
- **Breaking:** In-process calls serialize their parameters like remote calls, and the masked-failure and API key startup logs move to new log categories.
- `AddPolhemPayload()`, `ApiClientInfo.PayloadOptions` and `PolhemPayload` build the payload options, and `AddPolhemApiKeyGateCheck()` adds the API key startup check to HTTP hosts.

## [1.1.0] - 2026-09-30

Details and migration steps: [docs/en/changelogs/1.1.0.md](docs/en/changelogs/1.1.0.md)

- **Breaking:** `Polhem.Base` is renamed to `Polhem.Core`, the package ID and every namespace, as a one-time exception to semantic versioning within 1.x ([ADR-048](maintainers/adr/adr-048-rename-base-to-core-in-1-1.md)).
- **Breaking:** The built-in JSON-RPC type namespace allowlist names `Polhem.Core` instead of `Polhem.Base`.
- The user documents are grouped into topic folders under `docs/<lang>/`, so links to their old paths no longer resolve.
- The `Web.Js.Demo` sample is removed; browser clients use [polhem-connector-js](https://github.com/polhem-dev/polhem-connector-js).

## [1.0.0] - 2026-09-28

Details and migration steps: [docs/en/changelogs/1.0.0.md](docs/en/changelogs/1.0.0.md)

- **Breaking:** Polhem continues Bee.NET 4.33.0 under a new name: packages, namespaces, types, the CLI, analyzer IDs, MSBuild properties and every other `Bee` name become `Polhem`, with no compatibility layer.
- **Breaking:** A pre-release review renamed, moved, sealed or removed public types and gave the client API a service provider and cancellation tokens.
- **Breaking:** Stored access tokens and the old password hash format are replaced, so existing sessions end and accounts with old hashes need a password reset.
- **Breaking:** The server checks record scope, request bodies and anonymous calls more strictly, enforces required fields on save and returns one page from `GetList` without paging.
- **Breaking (wire):** The wire carries `Polhem.*` type names and a reshaped contract, so a Bee.NET client and a Polhem server cannot talk to each other.
- Built-in text is English with `zh-TW` translations that follow the user's culture, and the Avalonia heads run on iOS, Android and the browser.
