# Getting Started

[繁體中文](../../zh-TW/getting-started/getting-started.md) · [← Docs Index](../README.md)

> Build your first Polhem backend from an empty folder: install the packages, materialise a `DefinePath`, wire the DI container, publish the JSON-RPC endpoint, add one business object, and call it from a client.

This walkthrough builds **your own project**. If you would rather see the framework running before writing anything, the repository's [`samples/`](../../../samples/README.md) folder has control demo centers, and [`apps/Polhem.Northwind`](../../../apps/Polhem.Northwind/README.md) is a complete application.

To skip the wiring and start from a project that already has it, use a template:
`dotnet new install Polhem.Templates`, then `dotnet new polhem-avalonia -n MyApp --database Sqlite`, or one of the
Blazor templates (see [Polhem.Templates](../../../tools/Polhem.Templates/README.md)). This page shows what the
JSON-RPC server of `polhem-avalonia` and `polhem-blazor-wasm` sets up.

Each step links to the document that covers it in depth. Everything shown here is the minimum that runs; nothing is repeated from those documents.

---

## Prerequisites

- **.NET SDK 10.0.400 or later.** The analyzers in the `Polhem.Definition` package need its compiler.
- **A database.** Any of SQL Server, PostgreSQL, MySQL, Oracle or SQLite. SQLite needs no server and is used below.

## 1. Create the project and add the packages

```bash
dotnet new web -o MyApp.Server
cd MyApp.Server
dotnet add package Polhem.Hosting
dotnet add package Polhem.JsonRpc.AspNetCore --version 1.4.0
dotnet add package Polhem.Db
dotnet add package Microsoft.Data.Sqlite
```

`Microsoft.Data.Sqlite` is the ADO.NET driver for the SQLite database used below. The framework ships no driver;
step 3 lists the package for each database.

**Which host packages?** `Polhem.Hosting` is the composition root. `Polhem.JsonRpc.AspNetCore` serves the API over HTTP; take the version the Polhem packages depend on, since they name one exact version of the `Polhem.JsonRpc` packages. If you are hosting outside ASP.NET Core — WinForms, WPF, Console, Worker Service — reference `Polhem.Hosting` alone and skip step 5.

## 2. Materialise the `DefinePath`

The framework boots from a directory of XML definition files (its `DefinePath`). Its default set — the settings files such as `SystemSettings.xml`, `DatabaseSettings.xml` and `DbCategorySettings.xml`, the `st_*` TableSchemas, and the shipped forms with their language resources — is embedded in `Polhem.Definition.dll`. `dotnet polhem defines list` prints the full list. Materialise it once, from the project folder:

```bash
dotnet tool install -g Polhem.Cli
dotnet polhem defines materialize --path ./Define
```

Skip-existing is the default, so re-running never overwrites your own edits. The same operation is available programmatically via `Polhem.Definition.Defaults.MaterializeTo(...)`.

Then edit `DatabaseSettings.xml` under `./Define`.

The master key, which protects the other keys in `SystemSettings.xml`, is not set in any definition file: the host
chooses where it comes from (step 4). By default that is the `POLHEM_MASTER_KEY` environment variable; this
walkthrough uses a key file instead.

**`DatabaseSettings.xml`** — add the database. The framework tables this walkthrough needs belong to the `common`
category, so one entry for it is enough:

```xml
<DatabaseSettings>
  <Items>
    <DatabaseItem Id="common" CategoryId="common" DatabaseType="SQLite"
                  ConnectionString="Data Source=myapp.db" />
  </Items>
</DatabaseSettings>
```

→ Every definition file and what it owns: [Definition Files Overview](../definitions/definition-files-overview.md). The full file list and consumer extension rules: [Framework-Reserved Names](../reference/framework-reserved-names.md).

## 3. Register your database dialect

The framework does not force every host to pull in every ADO.NET driver, so the dialect you use is registered explicitly:

```csharp
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers.Sqlite;
using Polhem.Definition.Database;
using Microsoft.Data.Sqlite;

DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());
```

Only SQLite needs the framework's own `SqliteProviderFactory` wrapper; the other four take the
vendor factory directly. The exact types per database:

| `DatabaseType` | ADO.NET provider factory | Dialect factory | NuGet package |
|----------------|--------------------------|-----------------|---------------|
| `SQLServer` | `SqlClientFactory.Instance` | `SqlDialectFactory` | `Microsoft.Data.SqlClient` |
| `PostgreSQL` | `NpgsqlFactory.Instance` | `PgDialectFactory` | `Npgsql` |
| `MySQL` | `MySqlConnectorFactory.Instance` | `MySqlDialectFactory` | `MySqlConnector` |
| `Oracle` | `OracleClientFactory.Instance` | `OracleDialectFactory` | `Oracle.ManagedDataAccess.Core` |
| `SQLite` | `new SqliteProviderFactory(SqliteFactory.Instance)` | `SqliteDialectFactory` | `Microsoft.Data.Sqlite` |

Each dialect factory lives in `Polhem.Db.Providers.<Vendor>`, so swap the `using` to match. For SQL
Server the pair becomes:

```csharp
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers.SqlServer;
using Polhem.Definition.Database;
using Microsoft.Data.SqlClient;

DbProviderRegistry.Register(DatabaseType.SQLServer, SqlClientFactory.Instance);
DbDialectRegistry.Register(DatabaseType.SQLServer, new SqlDialectFactory());
```

## 4. Wire the DI container

The whole `Program.cs`, starting with the two registrations of step 3:

```csharp
using Microsoft.Data.Sqlite;
using Polhem.Core;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers.Sqlite;
using Polhem.Db.Schema;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Security;
using Polhem.Definition.Storage;
using Polhem.Hosting.DependencyInjection;
using Polhem.JsonRpc.AspNetCore;

DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());

var builder = WebApplication.CreateBuilder(args);

var paths = new PathOptions { DefinePath = "./Define" };
var settings = SystemSettingsLoader.Load(paths);

SysInfo.Initialize(settings.CommonConfiguration);

builder.Services.AddPolhemFramework(
    settings.BackendConfiguration,
    paths,
    new PolhemFrameworkOptions
    {
        MasterKeyProvider = new FileMasterKeyProvider(Path.Combine(paths.DefinePath, "Master.key"), autoCreate: true),
    });
builder.Services.AddPolhemPayload(
    settings.CommonConfiguration.ApiPayloadOptions,
    settings.CommonConfiguration.IsDebugMode);

builder.Services.AddJsonRpcServer();
builder.Services.AddPolhemApiKeyGateCheck();

var app = builder.Build();

// Create the framework tables of the common category that do not exist yet.
var defineAccess = app.Services.GetRequiredService<IDefineAccess>();
var connectionManager = app.Services.GetRequiredService<IDbConnectionManager>();
var common = defineAccess.GetDbCategorySettings().Categories!["common"];
var schemaBuilder = new TableSchemaBuilder("common", defineAccess, connectionManager);
foreach (var table in common.Tables!)
    schemaBuilder.Execute("common", table.TableName);

app.MapJsonRpc("/api");
app.Run();
```

- `SysInfo.Initialize` sets process-wide values (the debug flag, the allowed type namespaces) that requests read; call
  it before the host starts serving. `AddPolhemPayload` registers the payload compressor and encryptor the settings
  name.
- **The framework does not create its tables.** Even an anonymous call reads `st_api_key` to check the `X-Api-Key`
  header (while the table does not exist, no key has been issued and any non-empty key passes; a lookup that fails
  for another reason rejects the call), and the cache-notify poller reads `st_cache_notify`. The loop creates every table `DbCategorySettings.xml` registers under `common`, and on later
  starts brings them in line with their TableSchema. A real application creates its own tables the same way, with
  one `TableSchemaBuilder` per database (see [Database Schema Upgrade](../database/database-schema-upgrade.md)).
- `AddPolhemApiKeyGateCheck` logs at startup while no API key has been issued (a warning in the Development
  environment, an error elsewhere). It reads `st_api_key` when the host starts, in `app.Run()`, so the tables created
  above exist by then. Only a host that serves the API over HTTP needs it.
- `FileMasterKeyProvider` with `autoCreate: true` writes `Define/Master.key` on the first start, and every later start
  reads the same key. Keep that file out of source control. Without `PolhemFrameworkOptions` the host reads the
  `POLHEM_MASTER_KEY` environment variable instead, which is what production deployments use. An
  `EnvironmentMasterKeyProvider` that auto-creates its key keeps it only in the process's environment, so every start
  gets a different key and values encrypted with the previous one can no longer be decrypted; use it only for a
  throwaway demo.
- Every backend host of one deployment must use the same master key: the encrypted keys and database passwords in
  the shared settings were encrypted with it. The `Polhem.Hosting` README describes the other ways to supply it,
  including your own `IMasterKeyProvider`, and how several hosts read one copy of the settings from the common
  database instead of keeping a copy of the files each.
- `./Define` and `Data Source=myapp.db` are relative to the working directory, so start the server from the
  project folder.

→ The startup flow diagram and what `AddPolhemFramework` registers: [Development Cookbook § Framework Initialization Order](../guides/development-cookbook.md#framework-initialization-order). The constraints behind the ordering: [Development Constraints § Initialization Order](../architecture/development-constraints.md#initialization-order-constraints).

## 5. Publish the JSON-RPC endpoint

The two calls of step 4 are the whole endpoint: `AddJsonRpcServer()` builds on the JSON-RPC options
`AddPolhemFramework` registered, and `app.MapJsonRpc("/api")` maps them to a route. There is no controller to write.

`POST /api` now speaks JSON-RPC 2.0. To run checks of your own on every call, add a filter:
`AddJsonRpcServer(options => options.Filters.Add(new MyFilter()))`. It runs inside the framework's own checks.

## 6. Write your first business object

A business object is reached by its **progId**. The framework reserves `System`, `AuditLog`, `AuditRule`, `PermissionModel`, `Role` and `User` (`ReservedProgIds`); any other progId is dispatched as a form business object, so inherit `FormBusinessObject` and mirror its constructor signature. Put the code in `BusinessObjects/EchoBusinessObject.cs`:

```csharp
using Polhem.Business;
using Polhem.Business.Form;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Security;

namespace MyApp.Server.BusinessObjects;

public class EchoArgs : BusinessArgs
{
    public string Message { get; set; } = string.Empty;
}

public class EchoResult : BusinessResult
{
    public string Response { get; set; } = string.Empty;
}

public class EchoBusinessObject : FormBusinessObject
{
    public EchoBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall)
    {
    }

    [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
    public virtual EchoResult Echo(EchoArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new EchoResult { Response = $"echo: {args.Message}" };
    }
}
```

`[ApiAccessControl]` is what makes the method reachable and decides its protection level: a call to a method no attribute covers is refused, and analyzer POLHEM3001 warns about such a method at build time. `Public` + `Anonymous` needs neither an access token nor the encryption handshake — appropriate for a first call, and **not** for real data.

The progId-to-type binding lives in `ProgramSettings.xml` — the framework-wide type registry. No resolution code is required. Step 2 wrote the file; add this entry to the `Items` of `Define/ProgramSettings.xml`:

```xml
<ProgramItem ProgId="Echo" DisplayName="Echo"
             BusinessObject="MyApp.Server.BusinessObjects.EchoBusinessObject, MyApp.Server" />
```

`BusinessObject` is an assembly-qualified type name; without it the progId runs on the framework's default
`FormBusinessObject`. The same entry can also bind a dedicated repository through the `Repository` attribute; the two
attributes are independent.

**Every form belongs here, with or without custom logic.** A form that reads or saves records declares what it offers,
such as `Actions="Create Read Update Delete"`, and a role must be granted it; a form the file does not list, or that declares
no `Actions`, is refused for every such call. `Echo` declares none, because its only method is anonymous and touches no records.

At startup the framework adds any reserved progId the file is missing and writes the file back (it creates the
file when it is absent), so you will find `System`, `AuditLog`, `AuditRule`, `PermissionModel`, `Role` and `User` entries
next to `Echo` after the first run. See [ADR-034](../../../maintainers/adr/adr-034-progid-type-registry.md).

→ Naming rules for `Args` / `Result` and the three-tier contract separation: [API ↔ BO Contract Design](../api/api-bo-contract-design.md). Which methods belong on an interface: [Development Constraints](../architecture/development-constraints.md).

## 7. Call it from a client

Start the server on a fixed port (`dotnet new web` picks a random one in `launchSettings.json`):

```bash
dotnet run --urls http://localhost:5050
```

From .NET, use `Polhem.Api.Client`, in a separate project:

```bash
dotnet new console -o MyApp.Client
cd MyApp.Client
dotnet add package Polhem.Api.Client
```

`Program.cs`:

```csharp
using Polhem.Api.Client;
using Polhem.JsonRpc.Payload;

var client = PolhemApiClient.CreateRemote("http://localhost:5050/api", apiKey: "my-demo-key");

var result = await client.Form("Echo").ExecuteAsync<EchoResponse>(
    "Echo",
    new EchoRequest { Message = "hello" },
    PayloadFormat.Plain);

Console.WriteLine(result.Response);

public class EchoRequest
{
    public string Message { get; set; } = string.Empty;
}

public class EchoResponse
{
    public string Response { get; set; } = string.Empty;
}
```

`dotnet run` prints `echo: hello`.

Keep the client's request / response DTOs separate from the server's `Args` / `Result` — that is how a third-party integrator sees the contract, and it keeps the wire shape honest.

Every call carries the `X-Api-Key` header. While no API key has been issued (`st_api_key` holds no enabled key), any
non-empty value is accepted, which is what `AddPolhemApiKeyGateCheck` warned about at startup. Once a key is issued, only
issued keys are. → [API Key Management](../security/api-key-management.md).

`PayloadFormat.Plain` matches the `Public` + `Anonymous` declaration above. A method that requires authentication or encryption needs `Login` first (`client.System.LoginAsync`), which issues the access token and, through an RSA handshake, the session encryption key; the client keeps both and every connector it hands out calls with them. Signing in names a company, whose accounts are in its company database, so it needs more than this walkthrough sets up: a `DatabaseItem` of the `company` category, its tables (`db upgrade`), and a company with its first user (`db seed-admin`). → [Initializing a New Deployment](../database/database-settings-guide.md#7-initializing-a-new-deployment).

→ Calling from JavaScript / TypeScript with no .NET on the client: [JSON-RPC Frontend Integration](../api/jsonrpc-frontend-integration.md). Every exposed method and its access control: [API Method Reference](../api/api-method-reference.md).

## 8. Define a form instead of writing code

The Echo object above is hand-written on purpose — it is the smallest thing that proves the pipe works. **Ordinary CRUD needs no business object at all**: declare a `FormSchema` plus its `TableSchema`, register the form in `ProgramSettings.xml` with its `Actions` and grant it to a role, and the framework generates the SQL, the list, and the save path from the definition.

That is the actual point of the framework, and it starts here → [Definition Files Overview](../definitions/definition-files-overview.md), then [Architecture Overview](../architecture/architecture-overview.md).

---

## Where to go next

| You want to | Read |
|-------------|------|
| Understand the design before going further | [Architecture Overview](../architecture/architecture-overview.md) |
| Know what every definition file does | [Definition Files Overview](../definitions/definition-files-overview.md) |
| Follow the full definition → API flow | [Development Cookbook](../guides/development-cookbook.md) |
| Compute fields and validate without code | [Expressions and Rules](../definitions/expression-rules.md) |
| Add authentication and permissions | [Permission & Authorization](../security/permission-authorization.md) |
| Push definition changes to a live database | [Database Schema Upgrade](../database/database-schema-upgrade.md) |

For a full working application built almost entirely from definitions, see [`apps/Polhem.Northwind`](../../../apps/Polhem.Northwind/README.md).
