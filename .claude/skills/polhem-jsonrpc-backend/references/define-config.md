# The Define/ settings tree

A handful of XML files plus the `TableSchema/` folder. They live under the host project's `Define/`, and `Program.cs`
locates them by walking up. Below is minimal content you can paste (a single-file SQLite dev setup).
`SystemSettings.xml` and `DatabaseSettings.xml` are yours to write; the other files are written from the framework's
defaults on the first run when they are missing (backend-bootstrap.md).
`apps/Polhem.Northwind/Define/` is the working reference; when this file and it disagree, that folder wins.

## SystemSettings.xml — root settings

```xml
<?xml version="1.0" encoding="utf-8"?>
<SystemSettings xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <CommonConfiguration>
    <Version>1.0.0</Version>
    <IsDebugMode>true</IsDebugMode>
    <!-- Extra namespaces allowed as payload type names, separated by '|'. The framework's own are always allowed.
         Needed only when your own types travel in Encoded / Encrypted bodies. -->
    <AllowedTypeNamespaces>Xxx.Server</AllowedTypeNamespaces>
    <!-- The body codec is not set here: each request declares it in the envelope; undeclared means MessagePack (adr-044). -->
    <ApiPayloadOptions>
      <Compressor>gzip</Compressor>
      <Encryptor>aes-cbc-hmac</Encryptor>
    </ApiPayloadOptions>
  </CommonConfiguration>
  <BackendConfiguration>
    <LogOptions>
      <DbAccess>
        <Level>Warning</Level>
        <AffectedRowThreshold>10000</AffectedRowThreshold>
        <ResultRowThreshold>10000</ResultRowThreshold>
        <ExecutionTimeThreshold>300</ExecutionTimeThreshold>
      </DbAccess>
    </LogOptions>
    <SecurityKeySettings />
  </BackendConfiguration>
  <FrontendConfiguration />
  <WebsiteConfiguration />
  <BackgroundServiceConfiguration />
</SystemSettings>
```

- **`AllowedTypeNamespaces` screens assembly names too.** A payload type name is accepted only when its namespace is
  allowed **and** its assembly's simple name equals or starts with an allowed entry (`WireTypeWhitelist` remarks).
  Listing the root namespace the assembly shares with its types (here `Xxx.Server`) covers both.
- The replaceable components (`<Components>` under `BackendConfiguration`) are the properties of `BackendComponents`
  (`src/Polhem.Definition/Settings/SystemSettings/BackendComponents.cs`); leave the element out to use the defaults.
  Business objects are not among them: they are bound in `ProgramSettings.xml`.

## DatabaseSettings.xml — logical DB id → connection string

A `DatabaseItem` whose `Id` is `common` is **required** (the router resolves the common scope to that literal id;
`st_company`, `st_session` and `st_cache_notify` live there). The accounts (`st_user`) and their roles are in the
**company** database, so sign-in needs an item of that category too. `Login` reaches it through the company's row in
`st_company` (`company_database_id`), which `db seed-admin` fills in. `db upgrade` needs an item for every category that
has tables, `log` included.

```xml
<?xml version="1.0" encoding="utf-8"?>
<DatabaseSettings xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <Items>
    <DatabaseItem Id="common" CategoryId="common" DisplayName="Common (SQLite)"
        DatabaseType="SQLite" ConnectionString="Data Source=|DataDirectory|xxx.db;Cache=Shared" />
    <DatabaseItem Id="company" CategoryId="company" DisplayName="Company (SQLite)"
        DatabaseType="SQLite" ConnectionString="Data Source=|DataDirectory|xxx.db;Cache=Shared" />
    <DatabaseItem Id="log" CategoryId="log" DisplayName="Log (SQLite)"
        DatabaseType="SQLite" ConnectionString="Data Source=|DataDirectory|xxx.db;Cache=Shared" />
  </Items>
</DatabaseSettings>
```

`|DataDirectory|` is the folder that holds `Define/`, so the server and the `db` commands open the same file whatever
their working directory.

## DbCategorySettings.xml — which tables belong to which category/DB

`db upgrade` builds the tables this file registers. The file written on the first run registers every framework table
under its category (`src/Polhem.Definition/Defaults/DbCategorySettings.xml`); **keep those entries**, since sign-in reads
tables in both `common` and `company`. Adding a table = a new `TableSchema` file + one `TableItem` in its category.
`CategoryId` values are `common` / `company` / `log`; the rules for which one a table belongs to are in
`.claude/rules/database.md`.

```xml
<DbCategory Id="company" DisplayName="Company database">
  <Tables>
    <!-- ... the framework's company tables ... -->
    <TableItem TableName="ft_xxx" DisplayName="Xxx" />
  </Tables>
</DbCategory>
```

## ProgramSettings.xml — the progId registry (server side)

One flat list of `ProgramItem`s. `BusinessObject` binds a progId to its business object class and `Repository` to its
repository class; both are **assembly-qualified type names** (`"Namespace.Type, AssemblyName"`) and both may be left
out to get the framework default.

```xml
<?xml version="1.0" encoding="utf-8"?>
<ProgramSettings xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <Items>
    <!-- Reserved progId. No BusinessObject → the framework's SystemBusinessObject; bind a subclass to replace the
         credential check (business-object.md). -->
    <ProgramItem ProgId="System" DisplayName="System" />
    <ProgramItem ProgId="Game" DisplayName="Game"
        BusinessObject="Xxx.Server.BusinessObjects.GameBO, Xxx.Server" />
    <!-- No BusinessObject → FormBusinessObject (definition-driven CRUD). A form declares the actions it offers in
         Actions, and without them every call on it is refused. These two forms come with the framework's defaults. -->
    <ProgramItem ProgId="Department" DisplayName="Department" Actions="Create Read Update Delete" />
    <ProgramItem ProgId="Employee" DisplayName="Employee" Actions="Create Read Update Delete" />
  </Items>
</ProgramSettings>
```

- At startup the framework adds any missing reserved progId and rewrites the file, comments included. Declaring the reserved entries yourself avoids that rewrite.
- **ProgramSettings is not the menu and is not served to clients**: `GetDefine` serves only the types on its remote
  allow-list (`SystemBusinessObject.Define.cs`), and `ProgramSettings` is not one of them.

## MenuSettings.xml — the navigation menu (only for UI heads)

A tree of `MenuFolder` / `MenuEntry` nodes; each `MenuEntry` names a `ProgId` registered in `ProgramSettings.xml`.
Clients fetch it through `GetDefine`. A backend that serves no menu-driven UI can leave it out.
`apps/Polhem.Northwind/Define/MenuSettings.xml` is a complete example, with the meaning of `Id` / `Visible` in its
header comment.

## TableSchema/

The physical DB schema, in one folder per category:
- `TableSchema/common/`, `company/` and `log/` `st_*.TableSchema.xml` — the framework's tables, for example
  `common/st_company` and `company/st_user`. Do not hand-write them: `AddPolhemBackend` writes them out from the
  framework's embedded defaults on the first run. **Commit them once written**; from then on the app's copies are
  authoritative, and they are not overwritten again
- `TableSchema/company/ft_xxx.TableSchema.xml` (your business tables; the folder name equals the CategoryId)

Each file defines `<Fields>` (`<DbField FieldName DbType Length>`) and `<Indexes>` (`<DbTableIndex>`). Polhem
convention columns: `sys_no` (AutoIncrement PK), `sys_rowid` (Guid relation key, unique `rx_`), `sys_id` (string
business code, unique `uk_`), `sys_name`. A foreign key is a `*_rowid` Guid column + an `fk_` index. The `{0}`
placeholder in an index name = the table name. The framework's reserved table names and progIds are listed in
`docs/en/reference/framework-reserved-names.md`.

> **dev runs without business tables**: `System.Ping` and anonymous actions of a BO that returns in-memory data work as
> soon as the server starts. `Login` works once the framework's tables exist in the common and the company database and
> the company and its account are seeded (`db upgrade`, `db seed-admin`). Business tables can be added gradually later.

## appsettings.json / launchSettings.json

- `appsettings.json`: logging, and the host's own `Polhem:` sections, such as `Polhem:MasterKeySource`
  (backend-bootstrap.md; the others are in `src/Polhem.Hosting/README.md`). The settings on this page stay in Define,
  the connection strings in `DatabaseSettings.xml` included.
- `launchSettings.json`: `applicationUrl` determines the dev port, and `ASPNETCORE_ENVIRONMENT` = `Development` makes
  `dotnet run` read `appsettings.Development.json`.
- **The API key is sent by the client** in `X-Api-Key`. Until the deployment issues a key (stored hashed in
  `st_api_key`), any non-empty value passes; `AddPolhemApiKeyGateCheck` logs that state at startup.
