# Polhem Framework

[繁體中文](https://github.com/polhem-dev/polhem/blob/main/README.zh-TW.md)

[![Build CI](https://github.com/polhem-dev/polhem/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)

Polhem Framework is an **N-Tier + Clean Architecture + MVVM** hybrid designed to accelerate the development of enterprise information systems. It adopts a **Definition-Driven Architecture**, using `FormSchema` as the single source of truth to drive UI layout, database schema, and business validation in a unified way.

> 📌 *N-tier* means the architecture is divided into more than three logical layers. In Polhem, the system is separated into at least five layers: presentation, API communication, business logic, data access, and database — each with a clearly defined responsibility.

All packages target **`net10.0`**.

## 🎬 Watch it in action

| Polhem + Avalonia | Polhem + Blazor Server |
|---|---|
| [![Polhem + Avalonia in 3 minutes](https://img.youtube.com/vi/OAlAgAuGdKE/hqdefault.jpg)](https://youtu.be/OAlAgAuGdKE) | [![Polhem + Blazor Server in under 3 minutes](https://img.youtube.com/vi/ek5rZvSzMfI/hqdefault.jpg)](https://youtu.be/ek5rZvSzMfI) |
| Create a project from the `polhem-avalonia` template, describe the forms in Excel, import them in DefineEditor, and run the same app on desktop, web, iOS and Android. Change the workbook, import it again, and the app follows. | Create a single Blazor Server project from the `polhem-blazor-server` template, import the same workbooks, and run it as a site. Change a layout in DefineEditor, open the form again, and it's there, from a wide screen to a phone. |
| [Highlights](https://youtu.be/OAlAgAuGdKE) (3 minutes) · [Full walkthrough](https://youtu.be/5WjUTwoPyGw) (about 10 minutes) | [Highlights](https://youtu.be/ek5rZvSzMfI) (2.5 minutes) · [Full walkthrough](https://youtu.be/HwQXMhrWtKM) (about 7 minutes) |
| Recorded with Polhem 1.9.0 | Recorded with Polhem 1.11.0 |

English narration with English and Traditional Chinese subtitles.

| From a document to a form |
|---|
| [![From a PDF or Word form to a .NET form with AI](https://img.youtube.com/vi/hkt_KAwcVro/hqdefault.jpg)](https://youtu.be/hkt_KAwcVro) |
| Import a form you already have, as a PDF, a Word file or a photo, into DefineEditor. An AI model drafts the form with you: the header, the line items, the totals and the fields that pick records from other forms. Adjust it in plain words, create the definitions, and the form is ready for data entry. |
| [Watch](https://youtu.be/hkt_KAwcVro) (3.5 minutes) · [Chinese version](https://youtu.be/ULkowf0RFhA) (3 minutes) |
| Recorded with Polhem 1.15.0 |

## 🚀 Try it live

No install needed: the [Polhem.Northwind](https://github.com/polhem-dev/polhem/blob/main/apps/Polhem.Northwind/README.md) demo runs online.

| Front end | Link |
|-----------|------|
| Blazor Server, MudBlazor | <https://polhem-northwind.onrender.com/> |
| Blazor WebAssembly, MudBlazor | <https://polhem-northwind.onrender.com/wasm/> |
| Blazor Server, Fluent UI | <https://polhem-northwind.onrender.com/fluent/> |
| Blazor WebAssembly, Fluent UI | <https://polhem-northwind.onrender.com/fluent-wasm/> |
| Avalonia (WebAssembly) | <https://polhem-northwind.onrender.com/web/> |

Sign in with `demo` / `demo`, or `demo-ro` / `demo` for the read-only account. It runs on a free host, so the first visit after a quiet spell can take about a minute, and the data resets when the service restarts.

## ✨ Features

- **Definition-Driven Architecture**: `FormSchema` serves as the single source of truth, automatically deriving UI layout (`FormLayout`), database schema (`TableSchema`), and validation rules — define once, sync everywhere.
- **N-Tier + Clean Architecture + MVVM**: Clear separation of presentation, API, business logic (BO), and data access layers, borrowing the best concepts from each pattern for enterprise information systems.
- **Cross-platform compatibility**: All packages target `net10.0` for modern .NET runtime support.
- **Multi-database support**: Built-in dialects for SQL Server, PostgreSQL, SQLite, MySQL, and Oracle; host applications register only what they use.
- **Modular components**: Decoupled libraries for core utilities, data, caching, business logic, and API hosting.
- **Rapid development**: Reusable base classes and FormSchema-driven CRUD reduce repetitive boilerplate.
- **Conventions enforced at build time**: Roslyn analyzers ship with the packages and register automatically, turning framework conventions — database scope selection, cross-file definition consistency, wire contract shape — into build diagnostics that name both the cause and the fix. See [Analyzer Rules](https://github.com/polhem-dev/polhem/blob/main/docs/en/reference/analyzer-rules.md).

## 📐 Architecture

For an in-depth look at the layered architecture, data flow, and design decisions behind Polhem, see the [Architecture Overview](https://github.com/polhem-dev/polhem/blob/main/docs/en/architecture/architecture-overview.md).

For guidelines on API Contract and BO Parameter design (Request/Response vs Args/Result), see the [API/BO Contract Design Principles](https://github.com/polhem-dev/polhem/blob/main/docs/en/api/api-bo-contract-design.md). The full catalog of public API methods, with each method's `[ApiAccessControl]` settings, lives in the [API Method Reference](https://github.com/polhem-dev/polhem/blob/main/docs/en/api/api-method-reference.md).

For calling the JSON-RPC API from a JavaScript / TypeScript frontend (React, Vue, Angular, vanilla — no .NET on the client), see the [JSON-RPC Frontend Integration Guide](https://github.com/polhem-dev/polhem/blob/main/docs/en/api/jsonrpc-frontend-integration.md).

For the full developer documentation index, see [docs/en/README.md](https://github.com/polhem-dev/polhem/blob/main/docs/en/README.md).

## 📦 Assembly

Each assembly below ships as a NuGet package of the same name. A JSON-RPC server starts with two of them, plus `Polhem.JsonRpc.AspNetCore` for the HTTP endpoint:

```bash
dotnet add package Polhem.Hosting
dotnet add package Polhem.JsonRpc.AspNetCore --version 1.4.0
dotnet add package Polhem.Db
```

[Getting Started](https://github.com/polhem-dev/polhem/blob/main/docs/en/getting-started/getting-started.md) continues from there.

> **1.x minor versions may contain breaking changes**, each marked in the
> [changelog](https://github.com/polhem-dev/polhem/blob/main/CHANGELOG.md) and described with its migration steps in
> that version's release notes. Pin the packages to one minor version,
> for example `Version="[1.5,1.6)"`. Semantic versioning applies from 2.0.0.

### Shared (Frontend / Backend)

| Package | Description |
|---|---|
| [Polhem.Core](https://www.nuget.org/packages/Polhem.Core) | Core utilities such as serialization, encryption, and general-purpose helpers. |
| [Polhem.Definition](https://www.nuget.org/packages/Polhem.Definition) | Defines system-wide structured types including FormSchema, field schemas, and layout configurations. |
| [Polhem.Expressions](https://www.nuget.org/packages/Polhem.Expressions) | Portable, sandboxed expression evaluator (DynamicExpresso-backed) for computed fields and validation rules; shared by the backend save and the live preview of the Avalonia and Blazor front ends, so both sides compute identically. |
| [Polhem.Api.Contracts](https://www.nuget.org/packages/Polhem.Api.Contracts) | Shared data contracts (request/response models) and the form connector contract (`IFormApiConnector`) used by both frontend and backend. |
| [Polhem.Api.Core](https://www.nuget.org/packages/Polhem.Api.Core) | The API wire layer both ends share: request and response messages, payload encryption, and the serialization pipeline. |

### Backend

| Package | Description |
|---|---|
| [Polhem.Repository.Abstractions](https://www.nuget.org/packages/Polhem.Repository.Abstractions) | Interface contracts for the business layer to access the data layer; boundary between Business Object and Repository. |
| [Polhem.ObjectCaching](https://www.nuget.org/packages/Polhem.ObjectCaching) | Runtime caching of FormSchema definitions and derived system data to improve performance. |
| [Polhem.Db](https://www.nuget.org/packages/Polhem.Db) | Database abstraction with dynamic SQL command generation and connection binding; ships dialects for SQL Server, PostgreSQL, SQLite, MySQL, and Oracle. |
| [Polhem.Repository](https://www.nuget.org/packages/Polhem.Repository) | Common repository base classes and FormSchema-driven data access mechanisms. |
| [Polhem.Business](https://www.nuget.org/packages/Polhem.Business) | Core business logic (Business Object / BO) implementing use-case workflows. |
| [Polhem.Api.Server](https://www.nuget.org/packages/Polhem.Api.Server) | The server side of the JSON-RPC API: dispatching calls to business objects, API key and authorization checks, method-level access control, and error mapping. |
| [Polhem.Hosting](https://www.nuget.org/packages/Polhem.Hosting) | Composition root — `AddPolhemFramework` extension registering all backend services into any `IServiceCollection` (no ASP.NET Core dependency). Used by ASP.NET Core, WinForms, Console, and Worker Service hosts. |

### Frontend

| Package | Description |
|---|---|
| [Polhem.Api.Client](https://www.nuget.org/packages/Polhem.Api.Client) | Client for invoking backend Business Objects in process or over HTTP (`PolhemApiClient.CreateLocal` / `CreateRemote`). |
| [Polhem.UI.Core](https://www.nuget.org/packages/Polhem.UI.Core) | Shared front-end layer referenced by every front end, the Blazor head included: the UI service contracts (`UIServices` / `IUserContext` / `IFormDefinitionSource`), the form value rules (`FormValueBinding`), the `FormDataObject` every head binds to, and the permission capability resolver. No transport; reaches the backend only through `Polhem.Api.Contracts`. |
| [Polhem.UI.ApiBridge](https://www.nuget.org/packages/Polhem.UI.ApiBridge) | Connects a single-user front end to a Polhem backend: client connection state (`ClientInfo`), endpoint and API key persistence (`IEndpointStorage` / `FileEndpointStorage`), and the API-backed `Polhem.UI.Core` services registered with `AddPolhemUIApiBridge()`. Not for multi-user hosts. |
| [Polhem.UI.Avalonia](https://www.nuget.org/packages/Polhem.UI.Avalonia) | Avalonia control library for desktop (Windows / macOS / Linux), browser (WebAssembly), iOS and Android heads; ships FormSchema-driven controls (`FormView` / `ListView` / `GridControl` plus a field-editor family with `FormScope` ambient binding, all backed by `FormDataObject`). Single `net10.0` TFM; Avalonia 12.0.0 + DataGrid 12.0.0 as lower bound. |
| [Polhem.UI.Avalonia.Shell](https://www.nuget.org/packages/Polhem.UI.Avalonia.Shell) | A ready-made Avalonia front end for a Polhem backend: connect, sign in to a company, and open every form of the server's menu. Shared by the desktop, browser, iOS and Android heads; an application derives from `ShellApplication`. |
| [Polhem.Web.Blazor](https://www.nuget.org/packages/Polhem.Web.Blazor) | The shared layer of the Blazor head (the component and field editor bases, `BlazorUserContext`), with no UI framework or host. |
| [Polhem.Web.Blazor.Mud](https://www.nuget.org/packages/Polhem.Web.Blazor.Mud) | The MudBlazor UI package of the Blazor head: the form page, record layout, grid, field editors, dialogs and shell. |
| [Polhem.Web.Blazor.Fluent](https://www.nuget.org/packages/Polhem.Web.Blazor.Fluent) | The Fluent UI package of the Blazor head, with the same pages and behavior as the MudBlazor one. |
| [Polhem.Web.Blazor.Server](https://www.nuget.org/packages/Polhem.Web.Blazor.Server) | The Blazor Server host of the Blazor head: the circuit client in Local or Remote mode, and the shell's registration and culture endpoint. |
| [Polhem.Web.Blazor.Wasm](https://www.nuget.org/packages/Polhem.Web.Blazor.Wasm) | The Blazor WebAssembly host of the Blazor head: the remote client and the shell's language switch. |

### Form drafting

| Package | Description |
|---|---|
| [Polhem.Definition.Drafting](https://www.nuget.org/packages/Polhem.Definition.Drafting) | Drafts a form from a paper document (a PDF, a Word document or photos) in a conversation with an AI model: reads the documents, runs the tools the model edits the draft with, and turns the draft into a `FormSchema` by fixed rules. Talks to any `IChatClient`; the application supplies its existing forms and its validation (`IFormDraftingHost`). See [Drafting Forms from Documents](https://github.com/polhem-dev/polhem/blob/main/docs/en/guides/document-form-drafting.md). |
| [Polhem.AI.Claude](https://www.nuget.org/packages/Polhem.AI.Claude) | The Claude provider for form drafting: an `IChatClient` over the Anthropic SDK that uses the credential of `ant auth login` or `ANTHROPIC_API_KEY`, and reports which one without reading it. |

### Tooling (dotnet tools and templates)

| Package | Install | Description |
|---|---|---|
| [Polhem.Cli](https://www.nuget.org/packages/Polhem.Cli) | `dotnet tool install -g Polhem.Cli` <br/>Upgrade: `dotnet tool update -g Polhem.Cli` | Framework CLI invoked as `dotnet polhem`: it materialises the framework's default define files, generates protected keys for `SystemSettings.xml` and works with form workbooks. The commands are in the [Polhem.Cli README](https://github.com/polhem-dev/polhem/blob/main/tools/Polhem.Cli/README.md); `dotnet polhem --help` lists them. |
| [Polhem.DefineEditor](https://www.nuget.org/packages/Polhem.DefineEditor) | `dotnet tool install Polhem.DefineEditor` (local tool) | Desktop editor for the definition files, invoked as `dotnet polhem-define [DefinePath]`; imports forms from Excel workbooks, or drafts them from documents with Claude. See the [DefineEditor README](https://github.com/polhem-dev/polhem/blob/main/tools/DefineEditor/README.md). |
| [Polhem.DbManager](https://www.nuget.org/packages/Polhem.DbManager) | `dotnet tool install -g Polhem.DbManager` | Database manager invoked as `polhem-db`: creates, checks and upgrades the databases a definition folder describes, for every supported database, without a project. DefineEditor runs it on demand. See the [DbManager README](https://github.com/polhem-dev/polhem/blob/main/tools/DbManager/README.md). |
| [Polhem.Templates](https://www.nuget.org/packages/Polhem.Templates) | `dotnet new install Polhem.Templates` | `dotnet new` templates for a new Polhem application: `polhem-avalonia`, and Blazor Server and Blazor WebAssembly sites on MudBlazor or Fluent UI. See the [Polhem.Templates README](https://github.com/polhem-dev/polhem/blob/main/tools/Polhem.Templates/README.md). |


## 🚀 Quick Start

Want to see Polhem running in 30 seconds?

```bash
# The server-side Blazor head of Northwind: backend in the same process, SQLite
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Blazor
```

To browse the controls without a backend, see the demo centers in [`samples/README.md`](https://github.com/polhem-dev/polhem/blob/main/samples/README.md).

Ready to build your own? [Getting Started](https://github.com/polhem-dev/polhem/blob/main/docs/en/getting-started/getting-started.md) walks through the same thing from an empty folder — packages, `DefinePath`, DI wiring, your first business object, and calling it from a client.

## 🌟 Featured demo — Polhem.Northwind

[`apps/Polhem.Northwind`](https://github.com/polhem-dev/polhem/blob/main/apps/Polhem.Northwind/README.md) is the flagship demo: the classic Northwind inventory case built almost entirely from definitions (master files, master-detail orders with lookups, exactly one hand-written business object — everything else is XML). The same shared `Polhem.Northwind.UI` runs on **four Avalonia heads** — Desktop, Browser (WASM), iOS, and Android — against one JSON-RPC server. **Four Blazor heads** — Server and WebAssembly, each on MudBlazor and on Fluent UI — open the same forms from the same definitions.

The same Order form rendered by each Avalonia head — same definitions, same controls, only the platform shell differs:

| Desktop | Browser (WASM) |
|---|---|
| <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/desktop-order-detail.png" alt="Desktop — order detail" width="420"> | <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/browser-order-detail.png" alt="Browser — order detail" width="420"> |

| iOS | Android |
|---|---|
| <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/ios-order-detail.png" alt="iOS — order detail" width="200"> | <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/android-order-detail.png" alt="Android — order detail" width="200"> |

More screens, the form catalog, and how to run it: [`apps/Polhem.Northwind/README.md`](https://github.com/polhem-dev/polhem/blob/main/apps/Polhem.Northwind/README.md).

## 💡 Sample Projects

The control demo centers live in-repo under [`samples/`](https://github.com/polhem-dev/polhem/blob/main/samples/README.md). There is one per UI framework, with the same topics and cases, so the same control behavior can be compared across frameworks. A complete application is in `apps/Polhem.Northwind`. Build them with `dotnet build samples/Polhem.Samples.slnx` (kept separate from the main `Polhem.slnx`, so the main CI/build stays unaffected).

| Category | Demo | Shows |
|----------|------|-------|
| Avalonia | [`Avalonia.DemoCenter`](https://github.com/polhem-dev/polhem/blob/main/samples/Avalonia.DemoCenter/README.md) | Topic-oriented control demo center: a navigation tree (topic → case), Demo/Source tabs and a Light/Dark toolbar; covers data binding, read-only/required, FormMode, layout, grid, native-vs-inherited parity (`Polhem.UI.Avalonia` on Semi.Avalonia, no backend) |
| Blazor | [`Blazor.Mud.DemoCenter`](https://github.com/polhem-dev/polhem/blob/main/samples/Blazor.Mud.DemoCenter/README.md) | The same topics and cases over `Polhem.Web.Blazor.Mud` (MudBlazor, no backend) |
| Blazor | [`Blazor.Fluent.DemoCenter`](https://github.com/polhem-dev/polhem/blob/main/samples/Blazor.Fluent.DemoCenter/README.md) | The same topics and cases over `Polhem.Web.Blazor.Fluent` (Fluent UI, no backend) |


## Migrating from Bee.NET

Polhem continues the [Bee.NET](https://github.com/jeff377/bee-library) framework (`Bee.*` packages) under a new name,
with no compatibility layer. What an upgrade has to change is in
[Migrating from Bee.NET](https://github.com/polhem-dev/polhem/blob/main/docs/en/guides/migrating-from-bee-net.md).

## Design decisions

The reasons behind the design are recorded in the
[architecture decision records](https://github.com/polhem-dev/polhem/blob/main/maintainers/adr/README.md).

## Contributing

See [CONTRIBUTING.md](https://github.com/polhem-dev/polhem/blob/main/CONTRIBUTING.md).

## License

[MIT](https://github.com/polhem-dev/polhem/blob/main/LICENSE.txt). Copyright (c) Polhem contributors.

## 📬 Contact & Follow

Polhem is maintained by the [polhem-dev](https://github.com/polhem-dev) organisation on GitHub.

- Questions, ideas and show-and-tell: [GitHub Discussions](https://github.com/polhem-dev/polhem/discussions)
- Bug reports and feature requests: [GitHub Issues](https://github.com/polhem-dev/polhem/issues)
