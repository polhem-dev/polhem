# Polhem.Hosting

> Composition root for the Polhem framework — registers the backend services into any `IServiceCollection`, with no ASP.NET Core dependency.

[繁體中文](README.zh-TW.md)

## Architecture Position

- **Layer**: Composition root (DI registration)
- **Position in the dependency graph**: see [Project Dependency Map](../../docs/en/architecture/dependency-map.md). Not enumerated here — the csproj files are the authority, and a prose copy in every package README drifts with nothing to catch it. These did: `Polhem.Hosting` was missing as a dependent from four of them for months after it was extracted.
- Also usable from hosts without ASP.NET Core: desktop heads that run the backend in-process, console, Worker Service and integration tests.

A composition root reaches across every layer by definition, so the "API layer must not reference the
Repository layer" constraint does not apply here. What does apply: this package holds **no SQL of its own**.
Its hosted services are shells — the cache-notify poller reads through `ICacheNotifyReader` (`Polhem.Db`) and
the default audit sink writes through `IAuditLogWriteRepository` (`Polhem.Repository.Abstractions`, implemented
in `Polhem.Repository`). The database initializer behind the `db` commands seeds the first administrator through
`IAdministratorSeedRepository` and gives existing rows their company through `ICompanyRowAssignmentRepository`.
`HostingHoldsNoSqlGateTests` (`tests/Polhem.Hosting.UnitTests`) fails when this package builds a `DbCommandSpec`
or `DbBatchSpec`, runs a statement through `DbAccess` (`Execute*`, `Query*`, `Update*`), or creates or runs an
ADO.NET command.

## Target Framework

- `net10.0`

## When to Reference This Package

| Host type | Reference |
|-----------|-----------|
| ASP.NET Core web host | `Polhem.Hosting`, plus `Polhem.JsonRpc.AspNetCore` for the HTTP endpoint |
| Desktop head running the backend in-process, console, Worker Service | `Polhem.Hosting` directly |
| Integration tests | `Polhem.Hosting` directly |

A head that only talks to a remote server (a `Polhem.Api.Client` consumer with remote endpoints) does not need
this package. A head that runs the backend in its own process references both: it builds the backend with
`AddPolhemFramework` and passes the resulting `IServiceProvider` to `PolhemApiClient.CreateLocal`.

## Key Public APIs

| Class / Member | Purpose |
|----------------|---------|
| `PolhemHostApplicationBuilderExtensions.AddPolhemBackend` | Brings the backend up in a host built with an `IHostApplicationBuilder` (a web application, a Worker Service, a generic host): finds the `Define` folder above the build output unless `PolhemBackendOptions.DefinePath` names one, adds the framework's default definitions it does not have yet, reads `SystemSettings.xml` (or, when a common database is named, the settings stored in it), initializes `SysInfo`, and calls `AddPolhemPayload` and `AddPolhemFramework`. Returns the `PathOptions` it registered |
| `PolhemFrameworkServiceCollectionExtensions.AddPolhemFramework` | Registers the framework services (`IDefineAccess`, `IDbAccessFactory`, `IBusinessObjectFactory`, the JSON-RPC dispatcher and its options, `IInProcessTransportFactory` (used by `PolhemApiClient.CreateLocal`), the hosted services, …) into the supplied `IServiceCollection` |
| `PolhemFrameworkServiceCollectionExtensions.AddPolhemApiKeyGateCheck` | Logs at startup while no API key has been issued. For a host that serves the API over HTTP |
| `PolhemFrameworkServiceCollectionExtensions.AddPolhemPayload` | Registers the payload options (compressor, encryptor, frame) the server reads and writes the payload envelope with, from `CommonConfiguration.ApiPayloadOptions`. Without it the defaults apply: gzip, aes-cbc-hmac, no frame. A .NET client keeps the same settings in `PolhemApiClient.PayloadOptions` |
| `IAuditLogSink` | Where audit records go. The default writes to the log database; register your own before `AddPolhemFramework` to send them elsewhere |
| `IDatabaseInitializer` | Creates the databases of `DatabaseSettings`, builds or upgrades the tables of `DbCategorySettings`, and seeds the first administrator and company. Registered by `AddPolhemFramework` |
| `DatabaseCommandLine.TryRun` | Runs the `db` commands (creating the databases, building and upgrading the tables, seeding the first administrator, …) from a host's command line, backed by `IDatabaseInitializer` |

## Usage

Register the database providers first (see the `Polhem.Db` README).

### ASP.NET Core host

```csharp
using Polhem.Hosting.DependencyInjection;
using Polhem.JsonRpc.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddPolhemBackend();
builder.Services.AddJsonRpcServer();
builder.Services.AddPolhemApiKeyGateCheck();

var app = builder.Build();
app.MapJsonRpc("/api");
app.Run();
```

`AddPolhemBackend` takes its options in a callback (`PolhemBackendOptions`): `DefinePath`, `CustomizePath`,
`MaterializeDefaults` and `MaterializeOptions`, `MasterKeyProvider`, `CommonDatabase`, `HostSecurity`, and
`ServiceSessionAccounts`. A host that builds no `IHostApplicationBuilder`, or that loads its settings another way, makes the same calls itself:
`SystemSettingsLoader.Load`, `SysInfo.Initialize`, `AddPolhemPayload` and `AddPolhemFramework` (whose
`PolhemFrameworkOptions` carries the master key provider and the service session accounts).

### Master key

The master key decrypts the encrypted keys in `SystemSettings.xml`; the file itself does not say where the key comes
from. By default the host reads it from the `POLHEM_MASTER_KEY` environment variable. `AddPolhemBackend` also reads the
`Polhem:MasterKeySource` configuration section, for example in `appsettings.Development.json`:

```json
{
  "Polhem": {
    "MasterKeySource": { "Type": "File", "Value": "Master.key", "AutoCreate": true }
  }
}
```

`Type` is `Environment` (`Value` names the variable) or `File` (`Value` is a path, relative to the definition folder).
`AutoCreate` creates a missing key, which suits a single development host only. To keep the key somewhere else, such
as a key vault, implement `IMasterKeyProvider` and set `PolhemBackendOptions.MasterKeyProvider`; it wins over the
section.

**Every backend host of one deployment must use the same master key**, since the encrypted keys and database
passwords in the shared settings were encrypted with it.

### Sessions for background work

`CreateSession` signs an account in to a company without a password, for host code that runs work on its behalf. It is
restricted to calls made in process without an access token, and to the accounts the host lists; none is listed by
default:

```json
{
  "Polhem": {
    "ServiceSessions": [ { "CompanyId": "c001", "UserId": "batch" } ]
  }
}
```

`UserId` is compared exactly with the stored login id. `PolhemBackendOptions.ServiceSessionAccounts` sets the list in
code and wins over the section; a host that calls `AddPolhemFramework` itself sets
`PolhemFrameworkOptions.ServiceSessionAccounts`. An entry without a valid company id and a user id
stops the host at startup. Give each
background job an account of its own, with only the roles the job needs, rather than listing a person's account.

Keep the section in one configuration source. .NET merges an array across sources entry by entry, so a shorter list in
`appsettings.Production.json` leaves the remaining entries of `appsettings.json` in force, and an empty one removes
nothing. A list set in code replaces the section.

In a front end that hosts the backend, such as Blazor Server in Local mode, the client of a visitor who has not signed in
can make this call as well, since `CreateSession` itself requires no session. Do not offer `CreateSession` through a page there.

### Settings shared by several hosts

By default each host reads `SystemSettings.xml` and `DatabaseSettings.xml` from its definition folder, so a deployment
with several backend hosts keeps one copy per host. A host can read both from the `st_define` table of its common
database instead; every host of the deployment then reads the same rows. Name the common database in the host's
configuration:

```json
{
  "Polhem": {
    "CommonDatabase": { "DatabaseType": "SQLServer", "ConnectionString": "Server=db;Database=common;..." },
    "Security": { "IsDebugMode": false, "AllowedTypeNamespaces": [ "Contoso.Models" ] }
  }
}
```

Supply the connection string as a secret (an environment variable such as
`Polhem__CommonDatabase__ConnectionString`, or a key vault configuration provider). It is used as it is: it cannot be
`enc:`-encrypted, because the key that decrypts database passwords is in the settings it is needed to read.
`PolhemBackendOptions.CommonDatabase` sets the same in code and wins over the section. Register the database's provider
and dialect before calling `AddPolhemBackend`.

In this mode:

- The stored `DatabaseSettings` holds the company and log databases. The host adds the `common` item from its own
  configuration; a stored `common` item stops the host.
- `IsDebugMode` and `AllowedTypeNamespaces` come from the host's `Polhem:Security` section (or
  `PolhemBackendOptions.HostSecurity`), so one change cannot turn them on for every host. Stored values for them stop
  the host. Outside this mode the section is refused: those values stay in `SystemSettings.xml`.
- Every other definition is kept in the same database, by `DbDefineStorage`; naming another storage in
  `BackendComponents.DefineStorage`, or another access than `CacheDefineAccess` in `BackendComponents.DefineAccess`,
  stops the host.
- **Write access to `st_define` is deployment authority.** The stored settings name the component and business object
  types every host loads, so grant it only to the people and tools that deploy the application.
- A missing settings row stops the host and names the row. The host never falls back to the files.
- A change saved on one host reaches the others through the cache-notify table. Settings read only while the services
  are registered, such as the component type names and the payload options, apply after a restart, and the host logs a
  warning naming each one that changed.

To put the settings and the other definitions in the database, run `polhem-db import` (the
[Polhem.DbManager](../../tools/DbManager/README.md#settings-in-the-common-database) tool) with the same two variables,
or call `DefinitionImporter.Import` with the definition folder and `CommonDatabaseOptions.FromConfiguration(configuration)`.
It creates the common database and its tables when they are missing, refuses the values a host refuses, and replaces
only the definitions that changed.

The design and the reasons are in
[ADR-069](../../maintainers/adr/adr-069-settings-from-the-common-database.md).

`AddJsonRpcServer` comes from `Polhem.JsonRpc.AspNetCore` and builds on the JSON-RPC options `AddPolhemFramework`
registered; `MapJsonRpc` publishes them at `POST /api`.

### Host without ASP.NET Core (a desktop head running the backend in-process)

The framework registers hosted services (reserved progId registration, the cache-notify poller, session cleanup,
the background audit writer), so build a generic host and start it. This needs the
`Microsoft.Extensions.Hosting` package.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Polhem.Api.Client;
using Polhem.Core;
using Polhem.Definition;
using Polhem.Hosting.DependencyInjection;

var paths = new PathOptions { DefinePath = definePath };
var settings = SystemSettingsLoader.Load(paths);
SysInfo.Initialize(settings.CommonConfiguration);

var builder = Host.CreateApplicationBuilder();
builder.Services.AddPolhemFramework(settings.BackendConfiguration, paths);
builder.Services.AddPolhemPayload(settings.CommonConfiguration.ApiPayloadOptions, settings.CommonConfiguration.IsDebugMode);
using var host = builder.Build();
await host.StartAsync();

// An in-process client takes the backend service provider instead of an endpoint URL. It signs in like a remote one.
var client = PolhemApiClient.CreateLocal(host.Services);
var login = await client.System.LoginAsync(companyId, userId, password);
```

A single-user head built on [`Polhem.UI.ApiBridge`](../Polhem.UI.ApiBridge/README.md) assigns `host.Services` to
`ClientInfo.LocalServiceProvider` instead, and the in-process `ClientInfo.ApiClient` dispatches to it.

### Initializing the databases

A host can create its databases, build its tables and seed the first administrator from its own command line. Check
for a `db` command after building the host and before starting it:

```csharp
if (DatabaseCommandLine.TryRun(host.Services, args) is int exitCode) return exitCode;
```

`dotnet run -- db create`, `db upgrade`, `db seed-admin --company <id>` and the other `db` commands then run without
starting the host. `dotnet run -- db` with no command prints them all; the
[DatabaseSettings guide](../../docs/en/database/database-settings-guide.md#7-initializing-a-new-deployment) describes
when to use each.

## Design Conventions

- **Composition root** — DI registration lives here, separated from the HTTP endpoint (which `Polhem.JsonRpc.AspNetCore` provides)
- **No ASP.NET Core dependency** — references only the `Microsoft.Extensions.DependencyInjection` and `Microsoft.Extensions.Hosting` abstractions, so non-web hosts can register the framework without pulling in the web stack
- **Replaceable implementations by type name** — the services listed in `BackendComponents` (in `SystemSettings.xml`), such as `IDefineAccess`, `ISessionInfoService`, `ICacheDataSourceProvider` and the `RepositoryFactory`, can be replaced by naming a type there; a blank entry means the framework default. A wrong type name fails at startup, naming the setting. Other services, such as `IBusinessObjectFactory`, are registered directly
- **Hosted services are internal** — the audit writer, cache-notify poller, expired session cleanup and startup checks are registered by `AddPolhemFramework` and configured through `BackendConfiguration`; `IAuditLogSink` is the public seam

## Directory Structure

- `DependencyInjection/` (namespace `Polhem.Hosting.DependencyInjection`):
  - `PolhemFrameworkServiceCollectionExtensions*.cs` -- `AddPolhemFramework` and its helpers
  - `PolhemHostApplicationBuilderExtensions.cs`, `PolhemBackendOptions.cs` -- `AddPolhemBackend` and its options
  - `BackendDefaultTypes.cs` -- the type names used when a `BackendComponents` entry is left blank
- `ApiKeys/` -- the startup warning while no API key has been issued
- `Audit/` -- `IAuditLogSink` and the internal audit writers
- `CacheNotify/` -- the cache-notify poller
- `CommonDatabase/` -- reading the settings from the common database
- `Database/` -- the startup checks of `DatabaseSettings` and of the tenants, the database initialization behind the `db` commands, and `DefinitionImporter`, which writes a definition folder into the common database
- `Session/` -- expired session cleanup
- `Registry/` -- startup registration and warning services
