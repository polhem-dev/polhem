---
name: polhem-jsonrpc-backend
description: "Build a JSON-RPC backend server on the Polhem packages (ASP.NET Core, POST /api) and call it from a client: bootstrap, the Define settings, custom business objects, sign-in, session and API key. Use for \"build a backend with Polhem\", \"Polhem JSON-RPC server\", \"set up AddPolhemFramework\", \"how Polhem.Api.Client calls the server\", \"connect an existing backend to Polhem\", even when not all of these words are used. Generic skeleton only; no app-specific business design."
---

# Building a JSON-RPC backend with Polhem

Polhem is a **definition-driven (XML) + reflection-dispatch** JSON-RPC backend framework. The server has almost no C#:
the framework's API executor, action string parsing, payload serialization, `[ApiAccessControl]` checks and CRUD
base methods all live in the `Polhem.*` NuGet packages. The host project is a thin shell: one csproj, `Program.cs`, a
bootstrap class, a few custom BOs, and the `Define/` settings tree.

**Understanding this saves a lot of trial and error**: most behavior is triggered by `Define/*.xml`, not by code you
write. That includes which class serves each progId.

## Authoritative references (the sources to copy from)

`apps/Polhem.Northwind` (same version as the framework, **the best blueprint**):
- `Polhem.Northwind.Server/` — the HTTP host (Program.cs)
- `Polhem.Northwind.Backend/` — `NorthwindBackend`, `NorthwindCredentials`, `NorthwindSchemaSeeder`, business objects
- `Define/` — the settings tree, including `ProgramSettings.xml`

`tools/Polhem.Templates/content/polhem-avalonia/src/PolhemApp.Server/` — the minimal host this skill's bootstrap
follows, without a seeder.

> Before you start, always open `Polhem.Northwind.Server/Program.cs` + `NorthwindBackend.cs` side by side. Interface
> members and element names change between versions; the app compiles against the current ones.

## Not applicable (use another skill)

- Need **business tables and their DB scope (common/company/log), several companies, a seeder** →
  **`polhem-app-scaffold`** (it builds on this skill's template and only adds those parts)
- Need **ERP definition-driven form CRUD** (`GetList`/`Save`/`Delete` on `FormBusinessObject`) →
  same as above; this skill's BO axis is the minimal `BusinessObject`
- **Adding a form** to an app that is already wired up → **`polhem-add-form`**
- **Adding a method to the framework's own BOs** → **`polhem-add-bo-method`**

## Request flow (build the mental model first)

```
client ──POST /api──▶ MapJsonRpc endpoint (Polhem.JsonRpc.AspNetCore) ─▶ JsonRpcDispatcher
   body: {jsonrpc:"2.0", method:"Game.GetLevels", params:{format, codec, type, value}, id}
   headers: X-Api-Key (every method except System.Ping)
            Authorization: Bearer <token> (optional; without it the call is anonymous)
        │
        ▼
  split method at the first "." = (ProgId, Action)
        │  PolhemObjectFactory: check X-Api-Key and Authorization (HTTP only), then
        │  IBusinessObjectFactory.CreateBusinessObject(token, progId, isLocalCall)
        │    → IBoTypeResolver (default ProgramSettingsBoTypeResolver: ProgramItem.BusinessObject)
        ▼
  Activator.CreateInstance(boType, ctx, token, progId, isLocalCall)
  resolve Action → PolhemAccessFilter checks [ApiAccessControl] → PolhemPayloadFilter decodes the body → invoke
        │
        ▼
  result → payload envelope (`PayloadEnvelope`, Polhem.JsonRpc.Payload) in the same format and codec as the request; the client deserializes it to TResult
```

**Single args / single result** is the hard rule for every action: `TResult Action(TArgs args)` (or
`async Task<TResult>`). `JsonRpcMethod.IsResolvableAction` (Polhem.JsonRpc.Server) decides what an action name can reach.

## Build steps

Do these in order; the full code for each step is in `references/`.

### 1. Project skeleton

Web project (`Microsoft.NET.Sdk.Web`, `net10.0`). Add the packages (with central package management, versions go in
`Directory.Packages.props`):

```xml
<PackageReference Include="Polhem.JsonRpc.AspNetCore" />  <!-- the POST /api endpoint -->
<PackageReference Include="Polhem.Business" />         <!-- BO base classes -->
<PackageReference Include="Polhem.Db" />               <!-- data access / dialect -->
<PackageReference Include="Polhem.Hosting" />          <!-- AddPolhemBackend, the db commands -->
<PackageReference Include="Microsoft.Data.Sqlite" />
```

Check the SQLite native bundle that `Microsoft.Data.Sqlite` pulls in for known vulnerabilities, and pin a patched
`SQLitePCLRaw.bundle_e_sqlite3` if needed; `apps/Polhem.Northwind/Polhem.Northwind.Backend/Polhem.Northwind.Backend.csproj` shows the
current choice.

### 2. `Program.cs`

`AddPolhemBackend` locates `Define/`, writes the framework's default definitions it lacks, reads the settings and
registers the framework:

```csharp
// Program.cs
DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());

var builder = WebApplication.CreateBuilder(args);
builder.AddPolhemBackend();
builder.Services.AddJsonRpcServer();           // on the options AddPolhemBackend registered
builder.Services.AddPolhemApiKeyGateCheck();   // startup log while no API key is issued
var app = builder.Build();
if (DatabaseCommandLine.TryRun(app.Services, args) is int exitCode) return exitCode;   // `dotnet run -- db ...`
app.MapJsonRpc("/api");
app.Run();
return 0;
```

The `using` lines, what `AddPolhemBackend` does, the development master key and the database commands are in
`references/backend-bootstrap.md`. A host that needs the steps one by one calls `SystemSettingsLoader.Load`,
`SysInfo.Initialize`, `AddPolhemPayload` and `AddPolhemFramework` itself (`src/Polhem.Hosting/README.md`).

### 3. No controller

`app.MapJsonRpc("/api")` of step 2 publishes `POST /api`; there is no controller to write. A check of your own on
every call is a filter: `AddJsonRpcServer(options => options.Filters.Add(new MyFilter()))`, which runs inside the
framework's checks.

### 4. The `Define/` settings tree

`Program.cs` walks up from `AppContext.BaseDirectory` to find the folder containing `SystemSettings.xml`. The role and
**minimal content** of each file are in `references/define-config.md`. Key points:
- `SystemSettings.xml` — compressor / encryptor, **`<AllowedTypeNamespaces>`** (needed when your own
  types travel in Encoded / Encrypted payloads). The body codec is **not** set here (adr-044).
- `DatabaseSettings.xml` — one `DatabaseItem` each for `common` (that exact `Id` is required), `company` and `log`; for
  development all three can name the same SQLite file.
- `DbCategorySettings.xml`, `TableSchema/` — the framework's own are written on the first run; add your tables to them.
- `ProgramSettings.xml` — the server-side registry: progId → BO class (and repository class).
- `MenuSettings.xml` — only when a UI head shows a menu.

### 5. Databases, the first account and sign-in

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company demo     # prompts for the password of the account `admin`
```

`System.Login` then works with the company `demo`, the user `admin` and that password. **Every sign-in names a
company**: `Login` finds the company in `st_company` (common database), checks the account in `st_user` of that
company's database, reads its roles and employee there, and writes the session to `st_session` (common database). A
session never changes company. Do not hand-write these tables or rows; `db upgrade` builds every table
`DbCategorySettings.xml` registers, and `db seed-admin` writes a company and an account that can sign in.

To check the password against something else, such as a directory service, subclass `SystemBusinessObject`, override
`AuthenticateUser(LoginArgs, CompanyInfo)`, and bind the reserved progId `System` to your subclass in
`ProgramSettings.xml`. The override replaces the password check only: it still returns the row id of an `st_user`
account the company can see. Full code in `references/business-object.md`.

### 6. Custom Business Object

A custom RPC BO inherits the **minimal `BusinessObject`** (`Polhem.Business`), **not** `FormBusinessObject` (that is
the ERP definition-driven form BO with GetList/Save/Delete; a typical app does not need it). Details in
`references/business-object.md`.

```csharp
public sealed class GameBO : BusinessObject
{
    // The factory calls Activator.CreateInstance(type, ctx, token, progId, isLocalCall),
    // and the BusinessObject base takes the same four arguments.
    public GameBO(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall) { }

    [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
    public GetLevelsResult GetLevels(GetLevelsArgs args) => new() { /* ... */ };
}
```
- args/result are **plain POCOs** that inherit `BusinessArgs`/`BusinessResult` (no serialization attributes).
- **Every action must be marked `[ApiAccessControl]`**, preferably on each method — methods without the attribute
  are rejected at call time (see pitfalls).
- Bind progId → BO with `BusinessObject="Ns.GameBO, Asm"` on a `ProgramItem` in `ProgramSettings.xml`. A progId with
  no binding resolves to `FormBusinessObject`; a binding that does not load fails the request rather than falling
  back. Replacing `IBoTypeResolver` in DI is possible, but a resolver that does not implement
  `Resolve(customizeId, progId)` loses the per-tenant overlay.

### 7. Client calls

The frontend only needs a reference to `Polhem.Api.Client`. **Do not use `FormApiConnector` for app actions** (it is
for ERP forms) — follow its pattern: inherit `ApiConnector` and build a **dedicated connector** that wraps each domain
action as a typed method. Details in `references/client.md`:

```csharp
public sealed class XxxApiConnector : ApiConnector
{
    public XxxApiConnector(PolhemApiClient client) : base(client) { }
    public Task<GetLevelsResponse> GetLevelsAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync<GetLevelsResponse>("Game", "GetLevels", new GetLevelsRequest(), PayloadFormat.Plain, cancellationToken);
}
// Caller:
var client = PolhemApiClient.CreateRemote(endpoint, "xxx-dev"); // any non-empty key passes until the deployment issues its first API key
var r = await new XxxApiConnector(client).GetLevelsAsync();
```
- endpoint: desktop `http://localhost:<port>/api`; **Android emulator `10.0.2.2`**, iOS simulator `localhost`;
  cleartext must be allowed during development.
- **With `PayloadFormat.Plain`, DTOs are matched by property name**, so the client does not need the server's types.
  Encoded / Encrypted bodies name their type and are decoded into the action's parameter type, so those calls need
  the args/result types shared between server and client (see `references/client.md`).

## Pitfalls (these will stall you for a long time)

- **`AddPolhemPayload` is easy to miss in a host that does not use `AddPolhemBackend`**: it applies the compressor and
  encryptor named in `SystemSettings.xml`, and `AddPolhemFramework` does not read them. Miss it and the built-in defaults (gzip, aes-cbc-hmac) apply whatever the
  file says. It does **not** choose the body codec: each request declares that, and a request that declares none
  is MessagePack (adr-044, `rules/serialization.md`).
- **Every action must be marked `[ApiAccessControl]`**: `ApiAccessValidator` rejects a method with no attribute on
  itself, its base definition or its class with `UnauthorizedAccessException`. `POLHEM3001`, an analyzer that ships
  inside the `Polhem.Definition` package, reports it at build time.
- **`X-Api-Key` is required for every method except `System.Ping`.** Until the deployment has an enabled key in
  `st_api_key`, any non-empty value passes; after that the value is verified (`ApiAuthorizationValidator` remarks).
  `Authorization: Bearer` is optional at the transport; whether a method admits an anonymous caller is its
  `ApiAccessRequirement`.
- **Your own types in Encoded / Encrypted payloads**: the envelope's type name is screened against
  `AllowedTypeNamespaces` (`|`-separated), **including the assembly name**, which must equal or start with an
  allowed entry. Listing the assembly's root namespace (for example `Xxx.Server`) covers both when they share it.
- **Your own types over MessagePack on iOS**: the framework registers formatters only for its own wire types
  (`src/Polhem.Api.Core/CLAUDE.md`). A host type goes through the contractless resolver, which needs dynamic code, and
  .NET for iOS has none. Use `PayloadFormat.Plain` for Public actions, or set the connector's `PayloadCodec` to
  `PayloadCodecNames.Json`.
- **A binding in `ProgramSettings.xml` that does not load fails the request** (`ProgramSettingsBoTypeResolver`
  remarks). It does not fall back to `FormBusinessObject`.
- **Define is located by walking up**: it is not copied to output by default, so run from inside the checkout
  (`dotnet run`), or set `CopyToOutputDirectory` on Define yourself.
- **master key**: it is not in `SystemSettings.xml` (a `<MasterKeySource>` there fails at load). The host picks an
  `IMasterKeyProvider`: `PolhemFrameworkOptions.MasterKeyProvider` / `PolhemBackendOptions.MasterKeyProvider` in code,
  or the `Polhem:MasterKeySource` configuration section (`Type` File/Environment, `Value`, `AutoCreate`) for
  `AddPolhemBackend`; the default reads `POLHEM_MASTER_KEY`. Every host of one deployment needs the same key, so
  auto-create is for a single dev host only.
- **Trimming**: the supported configurations are untrimmed and the SDK's default partial trim. `TrimMode=full` and
  NativeAOT are unsupported, and `POLHEM9004` warns about them (`rules/apple-mobile-trim.md`).

## Verification

1. Run the three `db` commands of step 5, then `dotnet run --project <server>` (note the dev port).
2. Call `System.Ping`, sign in with `LoginAsync(companyId, userId, password)`, and call your first action. For a Public action a `curl` with a Plain body works; a small console app (`Polhem.Api.Client`, see the probe at the
   end of `references/client.md`) also covers Encoded / Encrypted calls, whose envelope is impractical to build by
   hand.
3. Then connect the real frontend / mobile head.

## references/

- `backend-bootstrap.md` — full `Program.cs`, the development master key, and the `db` commands up to a first sign-in.
- `define-config.md` — the role of each Define XML file + minimal content you can paste.
- `business-object.md` — full code for the BO / args / result / the custom credential check.
- `client.md` — how to call `Polhem.Api.Client`, endpoints, the probe, and deserialization notes for mobile.
