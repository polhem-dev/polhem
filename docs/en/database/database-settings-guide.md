# DatabaseSettings & DbCategorySettings Guide

[繁體中文](../../zh-TW/database/database-settings-guide.md) · [← Docs Index](../README.md)

> This document explains the structure, positioning, access patterns, and runtime behavior of the two database-related settings files in the Polhem framework, helping developers understand the full chain of settings → connection → category routing.

## Table of Contents

1. [Overview](#1-overview)
2. [DatabaseSettings](#2-databasesettings)
3. [DbCategorySettings](#3-dbcategorysettings)
4. [Access Entry Points & Caching](#4-access-entry-points--caching)
5. [CategoryId Wiring](#5-categoryid-wiring)
6. [File Locations & Examples](#6-file-locations--examples)
7. [Initializing a New Deployment](#7-initializing-a-new-deployment)

---

## 1. Overview

The two settings files together support the chain of "FormSchema definition → logical category → physical connection". Their responsibilities split as follows:

| Settings File | Question Answered | Entities |
|---------------|-------------------|----------|
| **DatabaseSettings** | What "physical" database connections exist in the system? | DatabaseServer (server config) + DatabaseItem (connection items) |
| **DbCategorySettings** | What "logical" database categories exist? Which tables belong to each? | DbCategory (category) + TableItem (table registry) |

### Wiring Diagram

```text
FormSchema.CategoryId ─────┐
                           │
                           ├──► DbCategory.Id  (in DbCategorySettings)
                           │       └─ Tables  (tables registered for this category)
DatabaseItem.CategoryId ───┘

DatabaseItem.ServerId  ────► DatabaseServer.Id  (in DatabaseSettings.Servers)
```

Key concepts:
- **FormSchema.CategoryId** declares which logical category the form's tables belong to. At design time it decides the TableSchema output directory; at runtime it decides which scope (`DbScope`) the form's repository routes through (§5.4).
- **DatabaseItem.CategoryId** is used at deployment time: it declares which logical category the physical connection belongs to, used to derive "which tables this physical DB should contain".
- **DbCategory** is the common target of both. Its `Id` is one of the three framework categories `common`, `company` and `log` (the [`DbCategoryIds`](../../../src/Polhem.Definition/Database/DbCategoryIds.cs) constants); see §3.4 for what rejects other values.
- ⚠️ **At runtime, a connection is looked up by `DatabaseItem.Id` alone; the lookup reads neither `DatabaseItem.CategoryId` nor `DbCategorySettings`.**

### Logical vs Physical: Mapping Model

`DbCategory` is a **pure logical abstraction** — it only defines "which tables this category contains"; it does not correspond to a number of physical databases or specify where they should be deployed. `DatabaseItem.CategoryId` and `DbCategory.Id` form a **many-to-one** relationship — the same category can have multiple DatabaseItems. Common scenarios:

- **Single physical carrier** (e.g. `common`): 1 DatabaseItem
- **Multi-tenant partitioning** (e.g. `company`): N companies have N DatabaseItems (`company001`, `company002`...), each pointing to a separate physical DB for that company
- **Time-based archival partitioning** (e.g. `log`): partitioned by year with multiple DatabaseItems (`log_2024`, `log_2025`...), each pointing to a separate physical DB for that year
- The two partitioning dimensions can stack (e.g. partition a category by both company and year)

Multiple DatabaseItems may point to the same physical DB (consolidated deployment) or to separate physical DBs (distributed or multi-carrier deployment).

Four typical deployment scenarios (all using the three logical categories common / company / log as examples):

**Scenario 1: Consolidated deployment (one physical DB contains all three categories)**

```text
DatabaseSettings.Items (3 entries)                                Physical DBs (1)
─────────────────────────────                                     ────────────────
DatabaseItem  Id="common"   CategoryId="common"   DbName=erp ──┐
DatabaseItem  Id="company"  CategoryId="company"  DbName=erp ──┼──► erp (contains the common and
DatabaseItem  Id="log"      CategoryId="log"      DbName=erp ──┘     company tables, business tables
                                                                     such as ft_project, and the
                                                                     st_log_* log tables)
```

> `st_log_*` = the framework's opt-in log tables — the audit trail (`st_log_login`, `st_log_change`, `st_log_access`) plus the execution-anomaly records (`st_log_anomaly_api`, `st_log_anomaly_db`); the later scenarios abbreviate them as "log tables". "Common tables" and "company tables" likewise mean the framework tables registered under those categories. The tables of each category are listed in [`src/Polhem.Definition/Defaults/DbCategorySettings.xml`](../../../src/Polhem.Definition/Defaults/DbCategorySettings.xml); see also [Framework-Reserved Names §1](../reference/framework-reserved-names.md#1-system-tables-st_).

**Scenario 2: Distributed deployment (three physical DBs, one per logical category)**

```text
DatabaseSettings.Items (3 entries)                  Physical DBs (3)
─────────────────────────────                       ────────────────
DatabaseItem  Id="common"   CategoryId="common"   DbName=erp_common  ──► erp_common  (common tables)
DatabaseItem  Id="company"  CategoryId="company"  DbName=erp_company ──► erp_company (company tables, ft_project)
DatabaseItem  Id="log"      CategoryId="log"      DbName=erp_log     ──► erp_log     (log tables)
```

**Scenario 3: Multi-tenant deployment (1 entry each for shared categories + 1 entry per company for company)**

```text
DatabaseSettings.Items (2 + N entries)              Physical DBs (2 + N)
─────────────────────────────                       ────────────────
DatabaseItem  Id="common"      CategoryId="common"   ──► erp_common
DatabaseItem  Id="company001"  CategoryId="company"  ──► company001  (company tables, ft_project)
DatabaseItem  Id="company002"  CategoryId="company"  ──► company002  (company tables, ft_project)
DatabaseItem  Id="company003"  CategoryId="company"  ──► company003  (company tables, ft_project)
   ⋮          (one entry per company)
DatabaseItem  Id="log"         CategoryId="log"      ──► erp_log
```

The `companyXXX` physical DBs all have identical table structures (all derived from `DbCategory["company"].Tables`), but their data is separate. Which entry a company uses is not derived from its id: each company's row in `st_company` names its entry in the `company_database_id` column.

**Scenario 4: log archived by year (one log entry per year)**

```text
DatabaseSettings.Items (2 + Y entries)              Physical DBs (2 + Y)
─────────────────────────────                       ────────────────
DatabaseItem  Id="common"     CategoryId="common"   ──► erp_common
DatabaseItem  Id="company"    CategoryId="company"  ──► erp_company
DatabaseItem  Id="log_2024"   CategoryId="log"      ──► log_2024  (log tables)
DatabaseItem  Id="log_2025"   CategoryId="log"      ──► log_2025  (log tables)
DatabaseItem  Id="log_2026"   CategoryId="log"      ──► log_2026  (log tables)
   ⋮          (new entry per year)
```

The `log_YYYY` physical DBs all have identical table structures (all derived from `DbCategory["log"].Tables`). The application writes using the DatabaseId for the current year, and queries can aggregate across multiple DatabaseItems. Scenarios 3 and 4 can stack (e.g. partitioning by both company and year).

> ⚠️ Year-based entries serve **application-owned** log tables that the application routes itself (§5.4). The framework's own `st_log_*` writes and reads go through `DbScope.Log`, which always resolves to the entry with `Id="log"`; a deployment that turns on `AuditLogOptions` needs that entry in addition to any `log_YYYY` entries.

The application is unaware of the deployment shape: it always retrieves connections through `IDatabaseSettingsProvider.GetItem(databaseId)` (DI ctor injected). The only difference is how the application layer decides which `databaseId` to pass:

- Scenarios 1, 2: fixed mapping (category → DatabaseId)
- Scenario 3: looked up from the session's company: `SessionInfo.CompanyId` → `ICompanyInfoService` → `CompanyInfo.CompanyDatabaseId` (§5.4)
- Scenario 4: derived by the application from the current year (e.g. `$"log_{DateTime.UtcNow.Year}"`) for its own log tables; cross-year queries aggregate multiple entries

**Scenarios can be freely combined**: the four above are basic patterns — actual deployments can combine them in any way to meet cost / performance / operational needs. For example, in a multi-tenant scenario, to avoid "log centralizing all tenants" becoming a performance bottleneck, you can switch to "**company and log share the same physical DB per tenant**":

```text
DatabaseSettings.Items                                Physical DBs
─────────────────────────                             ────────────
DatabaseItem  Id="common"           CategoryId="common"   ──► erp_common
DatabaseItem  Id="company001"       CategoryId="company"  ──┐
DatabaseItem  Id="log_company001"   CategoryId="log"      ──┴► company001  (contains both ft_* and log_* tables)
DatabaseItem  Id="company002"       CategoryId="company"  ──┐
DatabaseItem  Id="log_company002"   CategoryId="log"      ──┴► company002  (contains both ft_* and log_* tables)
   ⋮          (2 DatabaseItems per company, sharing the same physical DB)
```

Each company has 2 DatabaseItems declaring company and log categories respectively, but their DbName points to the same physical DB — the physical DB contains both ft_* and log_* tables. Log data is distributed across tenants, avoiding cross-tenant centralization. As with Scenario 4, this applies to log tables the application routes itself: the framework's `st_log_*` tables stay on the single `Id="log"` entry, because `CompanyInfo` carries no per-company log database id.

Key principle: **Logical categories and physical deployment are two independent dimensions, freely combinable**. Choose the partitioning strategy based on data volume, query patterns, and operational cost. The framework's own routing uses the entries `common` and `log` and the `company_database_id` each company names (§5.4); any other entry is for the application to route.

---

## 2. DatabaseSettings

Definition location: [`src/Polhem.Definition/Settings/DatabaseSettings/`](../../../src/Polhem.Definition/Settings/DatabaseSettings/)

### 2.1 Structure

```text
DatabaseSettings
├── Servers : DatabaseServerCollection   shared server configurations (connection templates)
│     └── DatabaseServer
└── Items   : DatabaseItemCollection     actual database connection entries
      └── DatabaseItem
```

### 2.2 DatabaseServer Fields

Defines a "shared server configuration" that multiple DatabaseItems can reference to share connection templates and credentials.

| Field | Type | Purpose |
|-------|------|---------|
| `Id` | string | Server identifier (Key) |
| `DisplayName` | string | Display name |
| `DatabaseType` | DatabaseType | `SQLServer` / `PostgreSQL`, etc. |
| `ConnectionString` | string | Connection string template, can contain `{@DbName}` / `{@UserId}` / `{@Password}` placeholders |
| `UserId` | string | Login id, replaces `{@UserId}` |
| `Password` | string | Login password, replaces `{@Password}`; encrypted when saved (§2.6) |

### 2.3 DatabaseItem Fields

Defines a "physical connection entry" — the unit that actually establishes connections at runtime.

| Field | Type | Purpose |
|-------|------|---------|
| `Id` | string | Connection identifier (Key); callers retrieve connections by this id |
| `CategoryId` | string | Logical category id this entry belongs to (corresponds to `DbCategory.Id`) |
| `DisplayName` | string | Display name |
| `DatabaseType` | DatabaseType | `SQLServer` / `PostgreSQL`, etc. (ignored when `ServerId` is set; the Server's applies) |
| `ServerId` | string | Referenced DatabaseServer Id (optional) |
| `ConnectionString` | string | Standalone connection string (ignored when `ServerId` is set) |
| `DbName` | string | Database name, replaces `{@DbName}` |
| `UserId` | string | Login id (overrides Server settings) |
| `Password` | string | Login password (overrides Server settings); encrypted when saved (§2.6) |

> 📌 **DatabaseItem and logical category are many-to-one**: `CategoryId` is a single string, not a collection — each DatabaseItem belongs to exactly one category; but **the same category can have multiple DatabaseItems**, with common scenarios including multi-tenant partitioning (e.g. one company per entry under company) and time-based archival partitioning (e.g. one year per entry under log). See [§1 Logical vs Physical: Mapping Model](#logical-vs-physical-mapping-model).

### 2.4 Choosing Server vs Item

Two usage patterns:

- **Reference a Server**: `DatabaseItem.ServerId` points to a Server; the connection string template and `DatabaseType` come from the Server, and the Item only supplies `DbName` and (when needed) overrides `UserId` / `Password`. Suitable when multiple Items share the same server but use different DBs. A `ServerId` that names no Server is not caught when the file is loaded; it fails when the first connection for that Item is built.
- **Standalone configuration**: `ServerId` is left blank; specify `ConnectionString`, `UserId`, `Password` directly on the Item. Suitable for a single connection or when connection settings vary significantly.

### 2.5 Connection String Template Substitution

The connection string can use three placeholders that the framework substitutes when establishing connections ([`ConnectionStringTemplate.Resolve`](../../../src/Polhem.Db/Manager/ConnectionStringTemplate.cs)):

| Placeholder | Replacement Source |
|-------------|--------------------|
| `{@DbName}` | `DatabaseItem.DbName` |
| `{@UserId}` | `DatabaseItem.UserId` (falls back to `DatabaseServer.UserId` if empty) |
| `{@Password}` | `DatabaseItem.Password` (falls back to `DatabaseServer.Password` if empty) |

The template is parsed as a connection string and written back with `DbConnectionStringBuilder`, so a substituted value is quoted as the connection string grammar requires: a password containing `;` or `=` stays one value instead of ending the pair. Placeholders match case-insensitively and may sit inside a value (for example `Data Source=file:app_{@DbName}.db`). A placeholder whose value is empty is left in place. Because the whole string is rewritten when it contains a placeholder, keywords may come back in lower case and values quoted; both are ordinary connection string syntax.

Example:
```xml
<DatabaseServer Id="sql_main" DatabaseType="SQLServer"
                ConnectionString="Server=sql.example;Database={@DbName};User ID={@UserId};Password={@Password};" />
<DatabaseItem Id="company_main" CategoryId="company" ServerId="sql_main"
              DbName="erp_company" UserId="erp_user" Password="..." />
```

### 2.6 Password Encryption

`DatabaseServer.Password` and `DatabaseItem.Password` are encrypted in `DatabaseSettings.xml`. They are the only encrypted fields: the rest of the file, including the connection string template, `DbName` and `UserId`, is stored in plain text, so keep the password out of `ConnectionString` and supply it through `{@Password}`.

- **Encryption**: AES-CBC-HMAC with the `ConfigEncryptionKey` of `SystemSettings` (`BackendConfiguration.SecurityKeySettings`, itself stored encrypted under the master key). `AddPolhemFramework` decrypts it and passes it to `CacheDefineAccess` through its constructor.
- **Storage format**: `enc:` prefix + Base64-encoded ciphertext
- **Timing**: `CacheDefineAccess` runs the cryptor, not the XML serializer:
  - `SaveDatabaseSettings` encrypts every plain-text Password (`EncryptInPlace`) on a copy and writes the copy; the instance you pass in keeps its plain-text passwords. Values that already start with `enc:` pass through.
  - `GetDatabaseSettings` decrypts Passwords starting with `enc:` (`DecryptInPlace`). A value that fails to decrypt (bad Base64, HMAC mismatch) becomes an empty string. A plain-text password written into the file by hand is used as it is, and stays plain text until the settings are saved through `SaveDatabaseSettings`.
- **Without a key**: if `ConfigEncryptionKey` is empty, encryption and decryption are skipped: passwords are stored in plain text and `enc:` values are never decrypted. When the settings contain any password, `CacheDefineAccess` logs a warning the first time it loads them and every time it saves them. Use this only in development.

Implementation: [`DatabaseSettingsCryptor.cs`](../../../src/Polhem.Definition/Settings/DatabaseSettings/DatabaseSettingsCryptor.cs) — `EncryptInPlace` / `DecryptInPlace`.

### 2.7 SQLite File Paths

A relative SQLite path is opened relative to the working directory of the process, so a server, a second head and the
`polhem-db` tool started from different folders would each open a different file. Use an absolute path, or put the file
under `|DataDirectory|`:

```xml
<DatabaseItem Id="common" CategoryId="common" DatabaseType="SQLite"
              ConnectionString="Data Source=|DataDirectory|app.db" />
```

Microsoft.Data.Sqlite replaces the `|DataDirectory|` prefix with the `DataDirectory` value of the application domain.
`AddPolhemBackend` and `polhem-db` set that value to the folder that holds the definition folder (for `app/Define`,
`app`), unless the host has already set it, so every process that reads the same definitions opens the same file
([`DataDirectory`](../../../src/Polhem.Hosting/Database/DataDirectory.cs)). A host that does not call
`AddPolhemBackend` and sets nothing gets the provider's fallback, its own build output folder.

---

## 3. DbCategorySettings

Definition location: [`src/Polhem.Definition/Settings/DbCategorySettings/`](../../../src/Polhem.Definition/Settings/DbCategorySettings/)

### 3.1 Structure

```text
DbCategorySettings
└── Categories : DbCategoryCollection
      └── DbCategory
            └── Tables : TableItemCollection
                  └── TableItem
```

### 3.2 DbCategory Fields

| Field | Type | Purpose |
|-------|------|---------|
| `Id` | string | Category identifier (Key); FormSchema / DatabaseItem map by this id |
| `DisplayName` | string | Display name (e.g. "Common database") |
| `Tables` | TableItemCollection | Table registry under this category |

### 3.3 TableItem Fields

| Field | Type | Purpose |
|-------|------|---------|
| `TableName` | string | Table name (Key) |
| `DisplayName` | string | Display name (e.g. "User") |

The `Tables` child node is the **registry of which tables belong to this category**. It is what a deployment step reads to know which tables to create in a database of that category (§5.3), and analyzer POLHEM2001 warns when a form's table is not registered under the form's category (see [Analyzer Rules](../reference/analyzer-rules.md)). The runtime does not read it, and the table structure itself comes from the `TableSchema` and `FormSchema` files.

### 3.4 The Three Categories

The framework recognises exactly three logical categories, the constants of [`DbCategoryIds`](../../../src/Polhem.Definition/Database/DbCategoryIds.cs):

| Category Id | Purpose | Examples |
|-------------|---------|----------|
| `common` | Shared database — system tables shared across companies | `st_session`, `st_company`, `st_tenant` |
| `company` | Company database — business data, separate per company | `st_user`, `st_department`, `st_employee`, business tables such as `ft_project` |
| `log` | Log database — audit trail and execution anomalies, with frequent writes | `st_log_login`, `st_log_change` (opt-in), application log tables |

The framework's own tables and the category each one belongs to are listed in [`src/Polhem.Definition/Defaults/DbCategorySettings.xml`](../../../src/Polhem.Definition/Defaults/DbCategorySettings.xml), the file the framework ships; start from it instead of writing the framework's tables by hand. [Framework-Reserved Names](../reference/framework-reserved-names.md) explains what each table is for.

A table name belongs to one category. Several categories may share one physical database (scenario 1 in §1), and two
table schemas with one name would then describe two shapes of the same table. The framework's own names follow this,
and `FrameworkTableNameScopeGateTests` checks the shipped definitions.
Give your own tables names that no other category uses.

No other category id is accepted for a form or a `DbCategory` (a `DatabaseItem.CategoryId` is not checked by anything):

- At build time, analyzers POLHEM1001 and POLHEM1002 report an error for a `FormSchema/@CategoryId` or `DbCategory/@Id` outside the three, in the definition files the build sees (see [Analyzer Rules § Where the definition file rules read from](../reference/analyzer-rules.md#where-the-definition-file-rules-read-from)).
- At runtime, building the repository of a form whose `CategoryId` is anything else throws `InvalidOperationException` ("Unknown schema.CategoryId").

Custom tables, including an application's own log tables, are registered under one of the three categories.

**`common` is a framework contract**: the framework's system services (sessions, operators, tenants, companies, API keys, cache notifications) connect to the fixed `databaseId = "common"`, so a deployment needs a `DatabaseItem` with `Id="common"`, and by convention its `CategoryId` is `common` too. The entry is in `DatabaseSettings.xml`, or, when the settings are kept in the common database, the host adds it from its own configuration (§4.1). A host built with `AddPolhemFramework` checks this at startup: it calls `IDatabaseSettingsProvider.ValidateRequired()` before any other hosted service starts, and without a `common` entry that throws an `InvalidOperationException` and the host does not start.

`company` and `log` are the other framework categories. The framework ships opt-in `st_log_*` tables in `log` (off by default via `AuditLogOptions`) and reaches them through the entry with `Id="log"` (§5.4). A single-tenant setup may leave out the `log` entry only while auditing and anomaly logging stay disabled.

---

## 4. Access Entry Points & Caching

### 4.1 Unified Entry

Both settings are accessed through `IDefineAccess` (DI ctor injected):

```csharp
public class MyService(IDefineAccess defineAccess)
{
    public void Demo()
    {
        // Read
        DatabaseSettings dbSettings = defineAccess.GetDatabaseSettings();
        DbCategorySettings catSettings = defineAccess.GetDbCategorySettings();

        // Write
        defineAccess.SaveDatabaseSettings(dbSettings);
        defineAccess.SaveDbCategorySettings(catSettings);
    }
}
```

`IDefineAccess` is registered as a singleton during `AddPolhemFramework`, defaulting to `CacheDefineAccess`, which reads through `IDefineStorage`. Swap either one through the XML `Components` registry — a database-backed `IDefineStorage` is the supported way to move definitions off the file system. `DbCategorySettings` follows the storage. Clients do not implement `IDefineAccess`; they fetch definitions over the API through `ClientDefineAccess`.

`DatabaseSettings` does not follow `IDefineStorage`. Where `CacheDefineAccess` reads and writes it, together with `SystemSettings`, depends on the host's configuration:

- **Files (default)**: `<DefinePath>/DatabaseSettings.xml` (§6.1), whatever the `IDefineStorage`.
- **Common database**: when the host's configuration names the common database (`Polhem:CommonDatabase`), the settings are rows of `st_define` in that database, shared by every host that names it. The stored `DatabaseSettings` holds the other entries only: the host adds the `common` entry from its own configuration, and a stored `common` entry stops the host. `polhem-db import` puts the settings into the database.

See [Settings shared by several hosts](../../../src/Polhem.Hosting/README.md#settings-shared-by-several-hosts) for the configuration and the rules of the second mode.

### 4.2 Caching

Both settings are held centrally by the DI-registered [`ICacheContainer`](../../../src/Polhem.ObjectCaching/ICacheContainer.cs) (default implementation `CacheContainerService`). The holders are the cache objects themselves; loading is lazy per key on a cache miss (the underlying `ObjectCache<T>` calls `CreateInstance()` the first time a key is requested):

| Cache | Holder |
|-------|--------|
| `DatabaseSettings` | `ICacheContainer.DatabaseSettings` (`DatabaseSettingsCache`) |
| `DbCategorySettings` | `ICacheContainer.DbCategorySettings` (`DbCategorySettingsCache`) |

Behavior:
- **20-minute sliding expiration**: reloaded if not accessed for 20 minutes
- **Change detection on read**: a read compares the source with what was loaded and reloads when it changed. For a file source that is the file's last-write time, checked at most once per second per entry; for settings read from a database (`DbCategorySettings` in a database-backed storage, `DatabaseSettings` in the common database) it is that entry's cache-notify version. An edit made outside the process is therefore picked up by the next read after it, not pushed.
- **Save-then-invalidate**: calling `Save*` immediately clears the corresponding cache; the next `Get*` reloads

### 4.3 Common Lookups

```csharp
// Get a single connection entry (DI-injected IDatabaseSettingsProvider)
DatabaseItem item = dbSettingsProvider.GetItem("company_main");

// Get all tables under a category (via the indexer)
DbCategory company = catSettings.Categories!["company"];
foreach (var table in company.Tables!) { ... }
```

`IDatabaseSettingsProvider.GetItem` throws `KeyNotFoundException` when the id is not found, allowing callers to detect unknown connections.

### 4.4 API Access Restrictions

| Settings | Accessible via remote API? |
|----------|----------------------------|
| DatabaseSettings | ❌ No. A local call receives the file as stored, with passwords still in their `enc:` form |
| DbCategorySettings | ❌ No |

`SystemBusinessObject.GetDefine` serves a remote caller only the definition types a client needs to render forms and menus, and refuses every other type; both settings files are outside that list. A local call (an in-process client from `PolhemApiClient.CreateLocal`, for example tooling) may read them when it is signed in as an operator, which is how `ClientDefineAccess.GetDbCategorySettingsAsync` works; a company's session and a client that is not signed in are refused. Saving goes through `SaveDefine`, which is local-only and refuses a company's session as well. The allow-list itself is in the XML documentation of `SystemBusinessObject.GetDefine`.

---

## 5. CategoryId Wiring

`CategoryId` is the **central correlation key** of this design, threading through three layers:

### 5.1 FormSchema Definition Phase

Every FormSchema must declare its category:

```xml
<FormSchema ProgId="Project" CategoryId="company" ...>
  <FormTable TableName="Project" DbTableName="ft_project" ...>
    ...
  </FormTable>
</FormSchema>
```

When persisting, [`CacheDefineAccess.SaveFormSchema`](../../../src/Polhem.ObjectCaching/CacheDefineAccess.cs) enforces that `CategoryId` is non-empty (via [`TableSchemaGenerator.GetCategoryId`](../../../src/Polhem.Definition/Database/TableSchemaGenerator.cs)); otherwise it throws `InvalidOperationException`.

### 5.2 TableSchema Output Path

TableSchemas derived from FormSchemas are stored in directories grouped by CategoryId:

```text
<DefinePath>/TableSchema/
              ├── common/
              │     ├── st_session.TableSchema.xml
              │     └── ...
              ├── company/
              │     ├── st_employee.TableSchema.xml
              │     ├── ft_project.TableSchema.xml
              │     └── ...
              └── log/
                    ├── st_log_login.TableSchema.xml
                    └── ...
```

The framework's own TableSchema files ship under [`src/Polhem.Definition/Defaults/TableSchema/`](../../../src/Polhem.Definition/Defaults/TableSchema/) in the same layout.

Path resolution: [`PathOptions.GetTableSchemaFilePath(categoryId, tableName)`](../../../src/Polhem.Definition/PathOptions.cs) (DI ctor injected).

### 5.3 Deployment Phase: Deriving the Table List for Each Physical DB

`DatabaseItem.CategoryId` is used at the schema deployment phase (when creating or upgrading physical database table structures). The framework supplies the pieces (the category registry, the TableSchema files, and the schema comparison and upgrade API described in [Database Schema Upgrade](database-schema-upgrade.md)) and the runner that walks the DatabaseItems: `db upgrade`, or `IDatabaseInitializer.UpgradeTables` in code (§7). **The unit of computation is DatabaseItem**: for each DatabaseItem, the derivation and DDL flow runs once, applying to the physical DB pointed to by that DatabaseItem's connection.

Derivation flow for a single DatabaseItem:

1. Read `DatabaseItem.CategoryId` (e.g. `"company"`)
2. Get the registered table list from `DbCategorySettings.Categories["company"].Tables`
3. For each `TableName`, load the physical table structure from `<DefinePath>/TableSchema/company/{TableName}.TableSchema.xml`
4. Execute DDL on the physical DB through this DatabaseItem's connection (table creation or schema upgrade)

```text
[DatabaseItem]            [DbCategorySettings]              [TableSchema files]
 └─ CategoryId ─────────► DbCategory[id]                    └─ TableSchema/{cid}/{table}.xml
   ("company")             └─ Tables (tables for category)      └─ provides table structure
```

Because derivation runs independently per DatabaseItem, both deployment scenarios (single physical DB vs multiple physical DBs, see §1) are handled identically:

- **Scenario 1** (3 DatabaseItems all pointing to the same physical DB): derivation runs 3 times, all connecting to the same physical DB, building the common / company / log tables coexisting in that DB.
- **Scenario 2** (3 DatabaseItems pointing to 3 separate physical DBs): derivation runs 3 times, building tables on each respective physical DB; each physical DB only contains the tables for its category.

This design fully decouples schema definitions (which tables, what structure) from physical deployment (whether to split, how many DBs). Adding a table requires only changes to `DbCategorySettings.xml` and the corresponding FormSchema; changing the physical deployment layout requires only changes to the connection info of each DatabaseItem in `DatabaseSettings.xml`, leaving the definition files untouched.

### 5.4 Runtime: Database Access

⚠️ **At runtime, retrieving a connection goes entirely through `DatabaseItem.Id` and is completely independent of `DbCategorySettings`**:

```csharp
DatabaseItem item = dbSettingsProvider.GetItem(databaseId);
// Use item.ConnectionString / DbName / UserId / Password to establish the connection and run SQL
```

Application code chooses `databaseId` based on "which logical category the data belongs to" + "the current context (tenant, time, etc.)":

| Data to Access | Category | Deployment Scenario | DatabaseId Used |
|----------------|----------|---------------------|-----------------|
| Common tables (`st_session`, `st_company`, ...) | common | Any | Fixed string `"common"` (framework contract: `DatabaseItem.Id == "common"`) |
| Company tables (`st_user`, `st_employee`, business tables, ...) | company | Single company | The `company_database_id` of the company's `st_company` row, normally the one entry with `CategoryId=company` |
| Company tables | company | Multi-tenant | The `company_database_id` of the session's company (`SessionInfo.CompanyId` → `CompanyInfo.CompanyDatabaseId`) |
| Framework log tables (`st_log_*`) | log | Any | Fixed string `"log"` |
| Application log writes | log | Year-based archival | Chosen by the application, e.g. the `log_YYYY` for the current year (`$"log_{DateTime.UtcNow.Year}"`) |
| Application log cross-year queries | log | Year-based archival | Multiple DatabaseIds for the year range, queried separately and aggregated |

Regardless of the underlying scenario, the application always uses the same entry `IDatabaseSettingsProvider.GetItem(databaseId)`; the only difference is "how to derive the databaseId string from the current context".

For bo repos (the BO-layer Repositories) the framework provides `IRepositoryDatabaseRouter` (see [ADR-010 § "Later extension: runtime routing"](../../../maintainers/adr/adr-010-logical-database-category.md)) so that BO code does not have to derive the databaseId by hand:

| Source | How the databaseId is derived |
|--------|------------------------------|
| `DbScope.Common` | Fixed string `"common"` (no session required) |
| `DbScope.Log` | Fixed string `"log"` (no session required; a failed `Login` can write the audit log without a session) |
| `DbScope.Company` | `SessionInfo.CompanyId` (set at sign-in) → `CompanyInfo.CompanyDatabaseId` (looked up from `ICompanyInfoService`) |

BO methods consume the router via `BusinessObject.ResolveDatabaseId(DbScope)` or, for FormSchema-driven CRUD, the `CreateDataFormRepository(progId)` helper which routes automatically based on the schema's `CategoryId`.

Cross-DatabaseItem aggregation (e.g. log year-range queries) and explicit archive access (e.g. reading `log_2024`) are not part of the default routing path — the application layer specifies the target databaseId directly in a custom bo repo deriving from `RepositoryBase`, which takes its database access from `CreateDbAccess(databaseId)`. That access is unbound unless the id is the repository's own company database, so it is for data with no company; company data goes through `CreateDbAccess()`, or `CreateDbAccess(databaseId, companyId)` for code with no session, both bound to the company (§5.5).

`DatabaseItem.CategoryId` and `DbCategorySettings` serve the design phase (§5.1–5.2) and the deployment phase (§5.3) described above; looking up a connection uses neither. The operator console does read `DatabaseItem.CategoryId` on the running server, to list the company databases a new company can be placed in and to check the one chosen. At runtime, BO methods speak in terms of `DbScope` (the runtime access intent) rather than CategoryId strings; routing reads a CategoryId string in one place only, where a form repository turns its schema's `CategoryId` into a `DbScope` (§3.4).


### 5.5 Companies Sharing a Company Database

Several companies may name the same `DatabaseItem` as their `company_database_id`: paying customers can keep a database
each while trial companies share one, and the difference is only whether their ids point at the same item. A database
of its own keeps a company apart by itself; in a shared one, the rows say which company they belong to.

- Every table of a `company` form carries `sys_company_id`, the lowercase id of the company that owns the row, and its
  unique indexes lead with it, so a document number is unique within one company.
  `TableSchemaGenerator` adds both when it derives the table schema; a single-company database has the same columns, so
  moving a company to a database of its own copies data and changes no schema.
- The form repository stamps the session's company on every row it inserts and confines every read, update and delete
  to it. A relation join between two company forms also matches the company.
- Hand-written SQL in a repository runs through `CreateDbAccess()`, which is bound to the company: the statement names
  it with `{@CompanyId}`, and one that does not is refused. See
  [Customising the Repository for a ProgId](../guides/development-cookbook.md#customising-the-repository-for-a-progid).
- Company ids are stored in lowercase, up to 10 ASCII letters and digits; `Login` accepts any case.

A row whose `sys_company_id` is empty belongs to no company, and no company sees it. `db upgrade` gives such rows the
company of their database when only one company points at it (§7).

The reasons are in [ADR-062](../../../maintainers/adr/adr-062-row-level-tenancy.md).

### 5.6 Tenants and Company Groups

Every company belongs to a **tenant**, a row of `st_tenant` in the common database: the organization the company is part of.
`st_company.tenant_id` names it. Accounts of one company can be let into another only within one tenant, and only when the
tenant has a **head company** (`st_tenant.head_company_id`). Such a tenant is a **company group**. A tenant without a head
company is just companies that belong together, and a company whose tenant is empty or does not exist stands alone.

One setting in `SystemSettings.xml` says what kind of deployment this is. Set it when the deployment serves several customers:

```xml
<SystemSettings>
  <CommonConfiguration>
    <IsMultiTenant>true</IsMultiTenant>
  </CommonConfiguration>
</SystemSettings>
```

| | `IsMultiTenant` is `false` (default) | `IsMultiTenant` is `true` |
|---|---|---|
| For | One organization that runs Polhem for its own companies | One deployment that serves several customers |
| Tenants | One, `default`, which the framework creates | One for each customer, which an operator adds first |
| A new company | Joins that tenant | Must name an existing tenant |
| `db upgrade`, for a company without a tenant | Gives it that tenant | Gives it a tenant of its own, with the id and name of the company |
| Several tenants in `st_tenant` | The host does not start and says why | Expected |

No page of the operator console changes the setting: edit it where the host reads `SystemSettings` from (§4.1). It takes effect when the host restarts. It decides how tenants are managed, never who
may enter a company: that follows from the tenants alone.

> **Upgrading a deployment that already serves several customers:** set `IsMultiTenant` to `true` **before** running
> `db upgrade`. Otherwise all companies are put into one tenant. When that has happened, set it to `true`, restart, and move each
> customer's companies to a tenant of its own.

**Naming the head company.** Use `db seed-admin --head-company` ([§7](#7-initializing-a-new-deployment)), which also works for a
company that exists already, or the operator console: the **Tenants** page with `IsMultiTenant`, the top of the **Companies**
page without. The console calls `SetTenantHeadCompany`
([API Method Reference](../api/api-method-reference.md)). The change applies without a restart, on other servers once they poll.

**Managing tenants.** With `IsMultiTenant` an operator adds and renames tenants on the **Tenants** page of the console, and
moves a company to another tenant on its **Companies** page.

**What cannot be changed.** A tenant's id cannot be changed and a tenant cannot be deleted. While a grant exists, a disabled one
included, two changes are refused: another head company, or none, for the tenant; and another tenant for the company the
grant is for. Delete the grants first. The change is also refused while the database of the head company cannot be read. The head
company itself cannot move to another tenant until its tenant has a different head company or none.

**Disabling the head company** ends the sessions its accounts have in the other companies and lets none of them in again until it is
enabled. The other companies' own accounts are not affected.

The head company can let its accounts into the other companies
([Permission & Authorization Guide](../security/permission-authorization.md#let-the-head-companys-accounts-into-other-companies)).
The companies of a group may share a company database, have one each, or mix the two. The figure shows where the accounts are in
each case, with companies outside a group for comparison; [Deployment Scenarios](../guides/deployment-scenarios.md) explains how to
choose and set up each one.

![Four scenarios. In a group with one shared company database, the head company's account and its grants are in that database and let the user into companies a and b. In a group with a database for each company, the account and its grants are in the head company's database, and the databases of a and b hold a copy without a password. A single company with its own database has its own accounts and no grants. Unrelated companies sharing a database each have their own accounts and do not see each other's.](../guides/images/deployment-scenarios.svg)

| Data | Where it is |
|------|-------------|
| A head-company account, its password and its grants (`st_user`, `st_user_access`) | The head company's database only |
| The account's roles and employee record in a company | That company's database |
| A copy of the account's login id, name and enabled state (`st_user` with `is_projection` set) | Each other database with a company the account was let into |

The copy exists so that a company's data can join the person's name inside its own database. It holds no password, and signing
in, the grants and the roles never read it. It is written when the account is let in, when the head company changes the account,
and at each sign-in there. Deleting the grant keeps it, because older data still names the person. When a copy cannot be written
after a change of the account or a sign-in, the host logs an error and goes on: only the name shown is outdated. After a company moved to another database, or a database was
restored from a backup, write the copies again with [`db rebuild-group-accounts`](#7-initializing-a-new-deployment); it never
deletes one.

A company that shared the head company's database and moves to one made from a copy of it takes the head company's accounts
along, passwords included, and the command refuses to write over them. Turn them into copies first, **in the new database only**:
for each `st_user` row whose `sys_company_id` is the head company, set `is_projection` to true and `password` to an empty string.

A company's own accounts sign in while the head company's database is unavailable. An account that was let in cannot: the caller
gets the answer for a wrong password, and the host logs the reason. What needs the accounts let in fails until the database is
back: creating an account, whose login id cannot be checked, the account lookup of the employee form, and opening a role that
lists one of them. Do not move the head company to another database
without moving its rows of `st_user` and `st_user_access`.

A front end reads `CompanyInfo.IsInGroup` and `CompanyInfo.IsHeadCompany`, which it has after the sign-in, and
`SysInfo.IsMultiTenant`, once `SystemApiConnector.InitializeAsync` has fetched the server's configuration. They decide only what it
shows; the server never trusts them, and reads the tenant and its head company from the common database at each check.

The reasons are in [ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md), decisions 2, 5 and 6.

---

## 6. File Locations & Examples

### 6.1 File Paths

Settings kept in files are located at the root of `PathOptions.DefinePath`. With the settings in the common database, both are rows of `st_define` instead (§4.1).

| Settings | File Path | Resolution |
|----------|-----------|------------|
| DatabaseSettings | `<DefinePath>/DatabaseSettings.xml` | `PathOptions.GetDatabaseSettingsFilePath()` |
| DbCategorySettings | `<DefinePath>/DbCategorySettings.xml` | `PathOptions.GetDbCategorySettingsFilePath()` |

### 6.2 DatabaseSettings.xml Example

```xml
<?xml version="1.0" encoding="utf-8"?>
<DatabaseSettings xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                  xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <Servers>
    <DatabaseServer Id="sql_main" DisplayName="Main SQL Server"
                    DatabaseType="SQLServer"
                    ConnectionString="Server=sql.example;Database={@DbName};User ID={@UserId};Password={@Password};" />
  </Servers>
  <Items>
    <!-- common category: single physical carrier; Id matches CategoryId -->
    <DatabaseItem Id="common" CategoryId="common" DisplayName="Shared Database"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="erp_common" UserId="erp_user"
                  Password="enc:base64encodeddata..." />

    <!-- company category: multi-tenant partitioning, one entry per company -->
    <DatabaseItem Id="company001" CategoryId="company" DisplayName="Company 01 Database"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="company001" UserId="erp_user"
                  Password="enc:base64encodeddata..." />
    <DatabaseItem Id="company002" CategoryId="company" DisplayName="Company 02 Database"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="company002" UserId="erp_user"
                  Password="enc:base64encodeddata..." />

    <!-- log category: the framework's st_log_* tables are written through Id="log" -->
    <DatabaseItem Id="log" CategoryId="log" DisplayName="Log Database"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="erp_log" UserId="erp_user"
                  Password="enc:base64encodeddata..." />

    <!-- log category: optional year-based entries for application-owned log tables -->
    <DatabaseItem Id="log2026" CategoryId="log" DisplayName="2026 Application Log Database"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="log2026" UserId="erp_user"
                  Password="enc:base64encodeddata..." />
  </Items>
</DatabaseSettings>
```

### 6.3 DbCategorySettings.xml

Start from the file the framework ships, [`src/Polhem.Definition/Defaults/DbCategorySettings.xml`](../../../src/Polhem.Definition/Defaults/DbCategorySettings.xml), which registers every framework table under its category, and add your own tables to it. The shape, with the framework's entries shortened to `...`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<DbCategorySettings xmlns:xsd="http://www.w3.org/2001/XMLSchema"
                    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <Categories>
    <DbCategory Id="common" DisplayName="Common database">
      <Tables>
        <TableItem TableName="st_session" DisplayName="Session" />
        ...
      </Tables>
    </DbCategory>
    <DbCategory Id="company" DisplayName="Company database">
      <Tables>
        <TableItem TableName="st_department" DisplayName="Department" />
        <TableItem TableName="st_user" DisplayName="User" />
        ...
        <!-- your business tables -->
        <TableItem TableName="ft_project" DisplayName="Project" />
      </Tables>
    </DbCategory>
    <DbCategory Id="log" DisplayName="Log database">
      <Tables>
        <TableItem TableName="st_log_login" DisplayName="Login log" />
        ...
      </Tables>
    </DbCategory>
  </Categories>
</DbCategorySettings>
```

---

## 7. Initializing a New Deployment

A host built with `AddPolhemFramework` can bring an empty database server up to a first sign-in with three commands.
The host runs them through `DatabaseCommandLine` (in `Polhem.Hosting`) after it builds its service provider:

```csharp
var app = builder.Build();
if (DatabaseCommandLine.TryRun(app.Services, args) is int exitCode) return exitCode;
app.Run();
```

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company ACME
```

Without an application project, the dotnet tool [Polhem.DbManager](../../../tools/DbManager/README.md) runs the same
commands against a definition folder, with the drivers of every supported database: `polhem-db upgrade --define ./Define`.

The same operations are available in code through `IDatabaseInitializer`. Each command can be run again: what
already exists is left as it is.

| Command | What it does |
|---------|--------------|
| `db create` | For each `DatabaseItem`, creates the database its connection string names when it does not exist. |
| `db check` | Opens a connection to each `DatabaseItem` and reports `ok` or the engine's error. Nothing is created, except that SQLite creates an empty file when its connection string allows it. |
| `db upgrade [--dry-run] [--allow-narrowing] [--full-compare] [--table <name>]...` | For each category in `DbCategorySettings`, builds or upgrades every table in every `DatabaseItem` whose `CategoryId` is that category. `--table` limits it to the named tables and can be repeated; a name no category registers is reported and fails the command. `--dry-run` prints the statements without running them; `--allow-narrowing` permits changes that shorten a column. A table whose upgrade record in `st_table_upgrade` says it already has its current definition is not compared with the database; `--full-compare` compares every table, which finds a change made to a table by hand. Each table's line says `unchanged (upgrade record)` when its record was trusted, and notes when the previous upgrade of the table failed or did not finish. |
| `db add-company-column [--dry-run]` | Adds `sys_company_id` and company-led unique indexes to every table schema registered under the `company` category that lacks them, and saves the definitions. `--dry-run` lists them without saving. Run `db upgrade` afterwards to apply them to the databases. |
| `db seed-admin --company <id> [options]` | Creates a company in the common database and its first user in the company's database, and gives the user the `Administrator` role in the company. The company id is up to 10 ASCII letters and digits and is stored in lowercase (`ACME` becomes `acme`); signing in to the company accepts it in any case. Options: `--user` (default `admin`), `--name`, `--company-name`, `--company-database`, `--currency` (default `USD`), `--no-admin-role`, `--head-company` (makes the company the head company of its tenant), and with `IsMultiTenant` `--tenant` (required for a new company; the tenant is created when it does not exist) and `--tenant-name`. See [§5.6](#56-tenants-and-company-groups). |
| `db rebuild-group-accounts` | For each tenant that is a [company group](#56-tenants-and-company-groups), writes the copies of the head company's accounts in the other companies' databases again and reports how many were written for each company. Companies that share the head company's database are skipped. Disabled companies are included. A company that fails does not stop the others, and the command then ends with a failure. It also fails when no tenant has a head company, or a head company is disabled. |
| `db operator add --id <id> [--name <name>]`, `db operator disable --id <id>`, `db operator reset --id <id>` | Manages the deployment operator accounts in the common table `st_operator`, which sign in on the operator page and belong to no company ([Permission & Authorization, Part 3](../security/permission-authorization.md)). `add` creates an account, `disable` disables it and ends its sessions, and `reset` gives it a new password, ends its sessions, unlinks its external identities and enables it again. The id is up to 20 characters. |
| `db operator identities --id <id>`, `db operator unlink --id <id>` | `identities` lists the external identities linked to an operator account; `unlink` removes all of them and ends the account's sessions. The account's password stays as it is ([External sign-in of operators](../security/permission-authorization.md#external-sign-in-of-operators)). |

**`db create` per engine.** The login in the connection string needs permission to create databases. When it has
none, have a DBA create them and continue with `db upgrade`.

| Engine | Behavior |
|--------|----------|
| SQL Server, PostgreSQL, MySQL | Connects to the engine's administrative database and creates the named database. The name may contain only ASCII letters, digits and underscore, up to 63 characters, because a database name cannot be passed as a parameter. |
| SQLite | Creates the database file and its directory. An in-memory database has nothing to create. |
| Oracle | Creates nothing: the schema is created by a DBA. |

**SQL Server: `READ_COMMITTED_SNAPSHOT`.** It is recommended for every database of a deployment. By default SQL
Server locks what a query reads, so a list waits for a save in progress, and in rare cases one of the two fails with a
deadlock. With the option on, a query reads the last committed version instead, as PostgreSQL, MySQL and Oracle do.
`db create` turns it on for each database it creates. For one that exists already, created by an earlier version or by a DBA,
run this while no one uses it, because it ends the open transactions; row versions are kept in `tempdb`:

```sql
ALTER DATABASE [company] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
```

**`db upgrade`** needs a `DatabaseItem` for every category that has tables. A database item with an empty
`CategoryId` counts as belonging to the category its `Id` names.

After the tables, it gives every company without a tenant one ([§5.6](#56-tenants-and-company-groups)) and prints each. With
`--table`, it does so only when `st_company` or `st_tenant` is among the named tables.

Before it changes anything, `db upgrade` checks that the deployment is ready for companies sharing a database (§5.5),
and stops with the list of what to fix when it is not:

- A table schema under the `company` category without `sys_company_id`, such as one written by an earlier version.
  `db add-company-column` adds it.
- A company id in `st_company` that is not up to 10 lowercase ASCII letters and digits. It is not rewritten for you:
  renaming a company touches every place its id is stored.

Once the check passes, `st_company.sys_id` may narrow to the company id's width without `--allow-narrowing`. After the
tables, each row of a company table that has no `sys_company_id` is given the company whose `company_database_id`
names its database, and the count is printed. When several companies name that database, the rows are listed as a
problem and left for you to assign; a database no company names is left alone.

**`db operator`** reads the password of `add` and `reset` from the `POLHEM_OPERATOR_PASSWORD` environment variable, or
prompts for it without echoing; there is no command-line option for it. The commands create the business
object themselves rather than going through the API, so they need no session and nothing on the network: whoever can run
the host is trusted to create an operator. On a new deployment, `add` creates the first operator, who then signs in and
issues the first API key ([API Key Management](../security/api-key-management.md)).

**`db seed-admin`** never changes a row that already exists; in particular it never replaces an existing user's
password. The password is read from the `POLHEM_ADMIN_PASSWORD` environment variable, or prompted for without echoing;
there is no command-line option for it. `--company-database` may be omitted when exactly one `DatabaseItem` belongs to
the `company` category. The user belongs to the company, so it signs in with the company id, its user id and the
password.

Every call on a form needs a role that holds the action (see
[Permission & Authorization §3](../security/permission-authorization.md#3-grant-roles)), so the command also creates
an `Administrator` role in the company's database, assigns it to the user, and grants it every action of every
permission model, each with the `All` record scope. The models are the ones `ProgramSettings.xml` and
`PermissionModels.xml` compose, a form that no model claims included. Run the command again after registering more
forms: it adds the grants they need and changes nothing else, so a grant you narrowed keeps its scope. A company's own
models, stored in its database, are not read. `--no-admin-role` leaves roles alone.

Once an operator can sign in, further companies can also be added in the operator console, which creates the same
administrator and role. The console gives a new company the currency `USD`; use `db seed-admin --currency` for another.
Do not run `db seed-admin` while a company is being added in the console. When the server stopped during an add, the company
stays disabled: run `db seed-admin` for it, then enable it in the console.

The exit code is `0` on success, `1` when an item failed and `2` when the command line could not be understood.
`db create` and `db upgrade` never wait for input, and `db upgrade` writes each table's line as soon as the table is
done, followed by a one-line summary, so another program can run them and show the output as it arrives.
`db seed-admin` waits only when `POLHEM_ADMIN_PASSWORD` is not set, and `db operator add` and `reset` only when
`POLHEM_OPERATOR_PASSWORD` is not set. DefineEditor runs `db check` and `db upgrade` this
way, through Polhem.DbManager (see [its README](../../../tools/DefineEditor/README.md#database-work)).

---

## Related Documents

- [Architecture Overview](../architecture/architecture-overview.md) — Definition-Driven architecture overview
- [Development Cookbook](../guides/development-cookbook.md) — framework initialization and development flow
- [Database Naming Conventions](database-naming-conventions.md) — table / column naming rules
- [ADR-005: FormSchema-Driven Architecture](../../../maintainers/adr/adr-005-formschema-driven.md)
- [ADR-010: Logical Database Category](../../../maintainers/adr/adr-010-logical-database-category.md) — why DbCategory was introduced
