# Backend bootstrap template

`Program.cs` over `AddPolhemBackend`, and the commands that bring a new database up to a first sign-in. Replace `Xxx`
with your project name. The same host, generated and compiled by the template tests, is
`tools/Polhem.Templates/content/polhem-avalonia/src/PolhemApp.Server/`; `src/Polhem.Hosting/README.md` describes every
call. When this template and those disagree, those win.

## Program.cs

```csharp
using Microsoft.Data.Sqlite;
using Polhem.Db.Manager;
using Polhem.Db.Providers.Sqlite;
using Polhem.Definition.Database;
using Polhem.Hosting.Database;                // DatabaseCommandLine
using Polhem.Hosting.DependencyInjection;     // AddPolhemBackend, AddPolhemApiKeyGateCheck
using Polhem.JsonRpc.AspNetCore;              // AddJsonRpcServer, MapJsonRpc

// The framework does not register providers itself, so a host carries only the drivers it uses.
DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());

var builder = WebApplication.CreateBuilder(args);
builder.AddPolhemBackend();
builder.Services.AddJsonRpcServer();
// Logs while no API key has been issued.
builder.Services.AddPolhemApiKeyGateCheck();

var app = builder.Build();

// `dotnet run -- db create | upgrade | seed-admin` runs a database command and exits without starting the server.
if (DatabaseCommandLine.TryRun(app.Services, args) is int exitCode) return exitCode;

app.MapJsonRpc("/api");
app.Run();
return 0;
```

`AddPolhemBackend` does the following, so the host does not:

- finds the `Define` folder that holds `SystemSettings.xml`, walking up from the build output
  (`PolhemBackendOptions.DefinePath` names another);
- writes the framework's default definitions that folder does not have yet (`Defaults.MaterializeTo`): the
  `TableSchema` files of every framework table, `DbCategorySettings.xml`, `ProgramSettings.xml` and the framework's
  forms. It never overwrites a file. **Commit the written files**; from then on the app's copies are authoritative, and
  a difference from a later version's defaults is not drift. Do not switch to `Overwrite`, and do not add them to
  `.gitignore`;
- reads `SystemSettings.xml`, initializes `SysInfo`, and calls `AddPolhemPayload` and `AddPolhemFramework`;
- points `|DataDirectory|` in a connection string at the folder that holds `Define`.

Nothing else is registered: `Define/ProgramSettings.xml` binds each progId (the reserved `System` included) to its
business object, and the framework's resolver reads it. A host that wraps this in an `AddXxxBackend` extension, with a
customization layer and a seeder of its own, is `apps/Polhem.Northwind/Polhem.Northwind.Backend/NorthwindBackend.cs`.

## Master key

By default the host reads the `POLHEM_MASTER_KEY` environment variable. For development, let it create a key file on
the first run, in `appsettings.Development.json`:

```json
{
  "Polhem": {
    "MasterKeySource": { "Type": "File", "Value": "Master.key", "AutoCreate": true }
  }
}
```

The path is relative to `Define/`. Add `Master.key` to `.gitignore`. The section applies only in the Development
environment, which `dotnet run` takes from `launchSettings.json`, for the `db` commands as well. Every host of one
deployment needs the same key, so production sets the variable (or `PolhemBackendOptions.MasterKeyProvider`) and never
auto-creates.

## The databases and the first account

Do not hand-write table creation or an account row. After `DatabaseSettings.xml` names the databases (define-config.md):

```bash
dotnet run -- db create                      # create the databases that do not exist
dotnet run -- db upgrade                     # build the tables DbCategorySettings registers, in every category
dotnet run -- db seed-admin --company demo   # company `demo`, account `admin`, and the Administrator role
```

`seed-admin` prompts for the password, or reads it from the `POLHEM_ADMIN_PASSWORD` environment variable. It writes the
company to `st_company` in the common database, and the account and its role to the company's database. The client then
signs in with the company id, `admin` and that password.

- Run `db upgrade` again after adding or changing a `TableSchema`.
- Run `db seed-admin` for the same company again after registering a form: it adds the new form's grants to the
  Administrator role and leaves the account and its password alone.
- `dotnet run -- db` prints every command and option. What each one does is in
  `docs/en/database/database-settings-guide.md` § 7.
- To do the same from code, for a demo that must run from a fresh clone, call `IDatabaseInitializer`
  (`CreateDatabases`, `UpgradeTables`, `SeedAdministrator`), which backs the commands. A seeder that also writes
  business data belongs to `polhem-app-scaffold`.

## CORS (only when a WASM/browser head calls cross-origin)

`app.UseCors(...)` must come **before** `MapJsonRpc` so the OPTIONS preflight is answered first instead
of being blocked by access control. `apps/Polhem.Northwind/Polhem.Northwind.Server/Program.cs` shows the placement. Pure desktop / mobile
heads do not need it.
