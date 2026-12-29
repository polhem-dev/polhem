# Polhem.UI.Core

> Shared front-end layer for every Polhem front end: the service contracts a UI consumes, the form value rules every head shares, and the permission capability resolver. No transport.

[繁體中文](README.zh-TW.md)

## Architecture Position

- **Layer**: UI Layer (shared front-end foundation)
- **Position in the dependency graph**: see [Project Dependency Map](../../docs/en/architecture/dependency-map.md). Not enumerated here — the csproj files are the authority, and a prose copy in every package README drifts with nothing to catch it. These did: `Polhem.Hosting` was missing as a dependent from four of them for months after it was extracted.
- Every front end references it, the Blazor shared layer (`Polhem.Web.Blazor`) included. It reaches the backend only through the contracts in `Polhem.Api.Contracts`; it references neither `Polhem.Api.Client` nor `Polhem.Api.Core`. The reasons are in [ADR-054](../../maintainers/adr/adr-054-front-end-decoupled-from-api-client.md).
- Connecting a single-user head to a Polhem backend is the job of [`Polhem.UI.ApiBridge`](../Polhem.UI.ApiBridge/README.md), which implements the contracts below over the API client.

## Target Framework

- `net10.0` -- access to modern runtime APIs and performance improvements

## Overview

`Polhem.UI.Core` is the framework-agnostic base every front end builds on. It declares what a UI needs from its
surroundings (the definitions of a form, the signed-in user's context, a connector per program) as contracts, and
holds the rules for a form's values that must be the same in every head. It carries no UI-framework types and no
transport: a UI built on it works against a Polhem backend through `Polhem.UI.ApiBridge`, or against the
application's own data through its own implementation of `IFormApiConnector`.

## Key Types

### Service Locator for Controls Created from Markup

- `UIServices` -- the process-wide `IServiceProvider` (`Provider`) that controls created by a XAML loader resolve their
  services from, with `Get<T>()` returning `null` when no provider is set or the service is not registered. A
  single-user head sets it once at startup; with nothing registered the controls run without a backend. A host that
  serves several users from one process must not use it.

### Front-End Service Contracts

- `IUserContext` -- the signed-in user as a front end sees it: `User`, `ProgramCapabilities` (per function),
  `Capabilities` (per permission model),
  `Company` and the deployment's `DefaultLanguage`.
- `Definitions/IFormDefinitionSource` -- supplies the form schema, the layout and the currency and unit masters a form
  view is built from. The implementation decides the language, and every instance it returns belongs to the caller.
- `Definitions/StorageDefinitionSource` -- an `IFormDefinitionSource` over an `IDefineStorage` (for example
  `FileDefineStorage` over a local folder), for a front end without a Polhem backend. It returns the definitions as
  stored, with no language resources and no tenant customization.
- The connector contract itself, `IFormApiConnector` / `IFormApiConnectorFactory`, is in `Polhem.Api.Contracts`
  (namespace `Polhem.Api.Contracts.Form`), so the API client can implement it without referencing the UI.

### Results for a Connector of Your Own

- `Connectors/FormListResult`, `FormDataResult`, `FormDeleteResult` -- simple records implementing the response
  interfaces of `Polhem.Api.Contracts.Form`, for an application that implements `IFormApiConnector` over its own data
  instead of a Polhem backend.

### Form Value Rules Shared by Every Head

- `FormValueBinding` -- converts between the values in a form's `DataSet` and the strings UI bindings exchange, and
  builds the empty `DataSet` a form starts from.
- `LiveComputationDegradation` -- why the live recomputation of computed fields stopped: the field whose expression
  failed, and the failure. Each head's `FormLiveComputation` exposes it. The recomputation itself takes the expression
  evaluator (`Polhem.Core.Expressions.IExpressionEvaluator`) and the user's time zone from its caller, so this package
  carries neither an expression engine nor process-wide state.
- `Criteria/QueryCriteria` -- the query conditions a user adds one row at a time (`CriteriaField`, `CriteriaRow`,
  `RelativeDate`), independent of the backend method; `GetListFilterConverter` turns them into the `FilterNode` of a
  list request. See [List Query Conditions](../../docs/en/guides/list-query-conditions.md).
- `Criteria/ColumnFilterCriteria` -- the column filters of a form list, kept as rows of its `QueryCriteria`, so the
  query pane shows them.

### The Form Data Object

- `DataObjects/FormDataObject` -- the data object the form views and field editors of every head bind to. It
  derives an in-memory `DataSet` (master row + detail tables) from `FormSchema`, exposes `GetField` / `SetField`
  (for the master row or a given row) for two-way binding, raises `FieldValueChanged` and `DataSetReplaced` when its
  values change, and runs `LoadAsync` / `SaveAsync` / `DeleteAsync` / `NewAsync` through an `IFormApiConnector`. A new
  row is seeded with the schema's defaults (a fresh `sys_rowid`, the link to the master, non-null values by type) and
  raises `RowAdded`; `BeginRowEdit` / `CommitRowEdit` / `CancelRowEdit` buffer the edits of one row, which raise
  `RowEditFieldChanged` until the commit publishes them. When the user changes a field marked `ValueChangeCallback`,
  it calls the business object back, writes what the server returns into the same row, and raises
  `FieldValueChangeApplied` or `FieldValueChangeFailed`.
- `DataObjects/FieldValueChangeFilter` -- which of those changes a bound field editor reacts to, and that an editor
  bound to one row does not reread it when the dataset is replaced.
- `Navigation/MenuRows` -- flattens a menu definition into the header and form rows a shell's menu shows.
- `Editing/IFieldEditor`, `Editing/GridEditMode` -- the binding contract every field editor implements and the editing
  model of a grid, the same in every head.
- The head that constructs it passes the signed-in user's time zone (`timeZoneProvider`), which a new row's dates
  default to; without one they default to UTC. Nothing in this package but `UIServices` itself reads `UIServices`,
  so the object is safe in a host that serves many users from one process; `UICoreServiceLocatorGateTests`
  (`tests/Polhem.UI.Core.UnitTests`) fails when that changes.

### Field Editor Rules Shared by Every Head

The field editors and grids of `Polhem.UI.Avalonia` and `Polhem.Web.Blazor` share one set of rules, so the heads
behave the same: whether a field accepts input, how numbers and dates are formatted and parsed, what a grid cell
shows, how a lookup selection is written back, and when a relation field offers to open its record. These rules
(except `TimeFieldFormat`, below), the CRUD preconditions of a form, the live recomputation engine and the paging and card
list state are internal to the framework's UI packages (the `InternalsVisibleTo` items in the project file); an
application reaches them through the heads' editors, grids and form views.

- `TimeFieldFormat` -- the value a time-of-day editor writes back.

### Permission Capabilities

- `Permissions/IElementCapabilityResolver`, `ElementCapabilityResolver`, `FieldCapability` -- turn the user's
  capabilities into element-level decisions (whether a command is offered, whether a field is visible or read-only).
- `Permissions/LayoutCapabilityApplier` -- applies those decisions to a form layout or a grid in place, hiding or
  marking read-only the sensitive fields; both the Avalonia views and the Blazor `FormPage` use it.

> Client-side capability resolution is **UX degradation only**. The backend remains the
> authoritative security boundary.

### Tree Commands and Drag and Drop

- `Trees/ITreeNodeCommandProvider`, `TreeNodeCommand` -- the commands a tree control offers for a node, such as in
  its context menu, independent of the UI framework.
- `Trees/ITreeNodeDragDropHandler`, `TreeNodeDropPosition` -- which nodes the user may drag, where they may be
  dropped, and applying a drop to the objects the nodes stand for.

The nodes are `ObjectTreeNode` from `Polhem.Definition.ObjectTree`, built by `ObjectTreeBuilder` from a definition or
by hand from any other hierarchy. The Avalonia `ObjectTreeView` takes both.

## Design Conventions

- **No transport** -- the package references `Polhem.Api.Contracts` only. `POLHEM9001` (`src/Directory.Build.targets`)
  fails the build on a reference to `Polhem.Api.Client`, `Polhem.Api.Core`, `Polhem.Api.Server` or `Polhem.UI.ApiBridge`.
- **Framework-agnostic** -- no UI-framework types, so the same contracts and rules serve every front end.
- **Resolution order in the views** -- a control uses its own property first, then its overridable `Resolve*` hook,
  then `UIServices.Provider`; with none of them it runs on what the host set.
- **Process-wide state stays out of multi-user hosts** -- `UIServices` is static. The Blazor packages use everything in this
  package but `UIServices`; `UIServicesUsageGateTests` (`tests/Polhem.Web.Blazor.Server.UnitTests`)
  fails when it references `UIServices` or `Polhem.UI.ApiBridge`, and `UICoreServiceLocatorGateTests`
  (`tests/Polhem.UI.Core.UnitTests`) fails when anything in this package but `UIServices` itself calls `UIServices`.
- **Nullable reference types** enabled (`<Nullable>enable</Nullable>`).

## Directory Structure

- project root -- `UIServices`, `IUserContext`, `FormValueBinding`, `LiveComputationDegradation`
- `DataObjects/` -- `FormDataObject`, `FieldValueChangedEventArgs`, `FieldValueChangeFilter`, `RowChangedEventArgs`
- `Navigation/` -- `MenuRows`
- `Editing/` -- `IFieldEditor`, `GridEditMode`
- `Definitions/` -- `IFormDefinitionSource`, `StorageDefinitionSource`
- `Fields/` -- `TimeFieldFormat`, `RelationTarget`, `FieldValueOrigin`, `FieldValueChangeAppliedEventArgs`,
  `FieldValueChangeFailedEventArgs`
- `Connectors/` -- `FormListResult`, `FormDataResult`, `FormDeleteResult`
- `Criteria/` -- the query conditions of a list (`QueryCriteria`, `CriteriaRow`, …), their conversion to a filter (`GetListFilterConverter`), the column filters (`ColumnFilterCriteria`) and the stored form of a user query (`UserQueryCodec`)
- `Lists/` -- `ColumnFilterKind`
- `Permissions/` -- `IElementCapabilityResolver`, `ElementCapabilityResolver`, `FieldCapability`, `LayoutCapabilityApplier`
- `Trees/` -- `ITreeNodeCommandProvider`, `TreeNodeCommand`, `ITreeNodeDragDropHandler`, `TreeNodeDropPosition`
