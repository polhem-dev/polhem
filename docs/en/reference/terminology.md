# Polhem Framework Terminology Reference (English ↔ Chinese)

[繁體中文](../../zh-TW/reference/terminology.md) · [← Docs Index](../README.md)

This document provides a standard term reference for technical writing, ensuring consistency between English and Chinese names.

---

## Table of Contents

1. [Architecture Patterns and Core Concepts](#1-architecture-patterns-and-core-concepts)
2. [Form Definition Layer (Polhem.Definition)](#2-form-definition-layer-polhemdefinition)
3. [Database Layer (Polhem.Db)](#3-database-layer-polhemdb)
4. [Business Logic Layer (Polhem.Business)](#4-business-logic-layer-polhembusiness)
5. [Repository Layer (Polhem.Repository)](#5-repository-layer-polhemrepository)
6. [API Layer (Polhem.Api.Core, Polhem.Api.Server)](#6-api-layer-polhemapicore-polhemapiserver)
7. [Caching Layer (Polhem.ObjectCaching)](#7-caching-layer-polhemobjectcaching)
8. [Connector Layer (Polhem.Api.Client)](#8-connector-layer-polhemapiclient)
9. [Infrastructure (Polhem.Core)](#9-infrastructure-polhemcore)
10. [Enumerations](#10-enumerations)
11. [System Fields](#11-system-fields)
12. [Configuration Files](#12-configuration-files)
13. [Frontend Layer (Polhem.UI.* / Polhem.Web.Blazor.*)](#13-frontend-layer-polhemui--polhemwebblazor)

---

## 1. Architecture Patterns and Core Concepts

| English | 中文 | Description |
|---------|------|-------------|
| Enterprise Information System | 企業資訊系統 | The kind of system Polhem targets: form-based enterprise information systems such as ERP, CRM, and HRM. Synonym: line-of-business (LOB) application |
| Definition-Driven Architecture | 定義導向架構 | Polhem's core architectural pattern, using structural definitions to uniformly drive UI, database, and business logic |
| Single Source of Truth | 唯一定義來源 | `FormSchema` as the system's only structural specification, avoiding duplicate implementations across three layers |
| `progId` | 程式識別碼 | A functional program's unique identifier string, and the key of the type registry: `ProgramSettings.xml` binds a BO and a repository to it, and the JSON-RPC `method` is `progId.action`. The model follows COM+'s ProgID (a registry key mapping to a component type) — see [ADR-034](../../../maintainers/adr/adr-034-progid-type-registry.md). Spelled `ProgId` as a C# property and as an XML attribute. For the ones the framework reserves, see [Framework-Reserved Names](framework-reserved-names.md) |
| NoCode | 零程式碼 | Definitions fully generated from `FormSchema` at design time; no code required |
| LowCode | 低程式碼 | Built on `FormSchema` with small overrides extending behavior |
| AnyCode | 全程式碼 | Fully implemented by the developer, not driven by `FormSchema` |
| Master-Detail Pattern | 主從資料模式 | A master record (Master) associated with multiple detail records (Detail) |
| Repository Dual-Track Strategy | Repository 雙軌策略 | CRUD driven by `FormSchema`; reports / batches use hand-written SQL in a custom repository that the BO calls (AnyCode) |
| N-Tier Architecture | N 層式架構 | Presentation → API → Business Logic → Data Access layered architecture |
| Clean Architecture | 整潔架構 | Dependency direction from outside in; the core layer does not depend on external frameworks |
| MVVM | MVVM 模式 | Model-View-ViewModel, used at the UI layer for data binding and state management |

---

## 2. Form Definition Layer (Polhem.Definition)

### Core Classes

| English | 中文 | Description |
|---------|------|-------------|
| `FormSchema` | 表單結構定義 | The definition hub, simultaneously driving UI, database structure, and validation rules |
| `FormTable` | 表單資料表 | Master or detail table definition inside a FormSchema |
| `FormField` | 表單欄位 | A single field inside a form table, with type, validation, and control information (carries `LangEnumName` for localized dropdown options) |
| `FormLayout` | 表單版面配置 | The UI projection of a FormSchema, describing field arrangement |
| `FormTableCollection` | 表單資料表集合 | A collection of all FormTables in a FormSchema |
| `FormLayoutGenerator` | 表單版面配置產生器 | Generates a FormLayout from a FormSchema **at design time**; the runtime reads the saved definition instead |
| `TableSchema` | 資料表結構 | The database projection of a FormSchema, mapping to physical table columns and indexes |
| `DbTableIndex` | 資料表索引 | Table index definition, including uniqueness and primary key information |
| `DbCategorySettings` | 資料庫類別設定 | A collection managing all logical database categories (common / company / log) |
| `DbCategory` | 資料庫類別 | A logical database category node, with `Id` ("common" / "company", etc.) and the list of tables it owns |
| `PathOptions` | 定義檔案路徑選項 | DI-injected options that provide standardized paths for definition files (FormSchema, TableSchema, etc.) |
| `SessionInfo` | 連線資訊 | Runtime user session state, including AccessToken, UserId, locale, time zone, and `CompanyId` (set at sign-in; a session never changes company) |
| `CompanyInfo` | 公司資訊 | Metadata describing a company; a session belongs to the one it signed in to: `CompanyId`, `CompanyName`, `CompanyDatabaseId` (the `DatabaseSettings` id used for the `company` category in the company's sessions) |
| `DbScope` | 資料庫範疇 | Type-safe enum representing a bo repo's database access intent: `Common` / `Company` / `Log`. Decoupled from `schema.CategoryId` (the string XML attribute) — same three values but the enum is the runtime intent passed to `IRepositoryDatabaseRouter` |
| `SortField` | 排序欄位 | A single sort field, with field name and direction |
| `SortFieldCollection` | 排序欄位集合 | A collection of multiple SortFields |

### Filter Conditions

| English | 中文 | Description |
|---------|------|-------------|
| `FilterCondition` | 篩選條件 | A single column condition (e.g. `Name LIKE '%Lee%'`, `Age > 18`) |
| `FilterGroup` | 篩選條件群組 | A condition tree node combining multiple conditions with AND / OR |
| `FilterNode` | 篩選節點介面 | The common interface of `FilterCondition` and `FilterGroup` |

### Logging

| English | 中文 | Description |
|---------|------|-------------|
| `LogOptions` | 日誌選項 | Configuration parameters for logging behavior |
| `DbAccessAnomalyLogOptions` | 資料庫存取異常日誌選項 | Logging configuration for database access anomalies (thresholds consumed by the DB anomaly recorder) |
| `IAuditLogWriter` | 稽核日誌寫入介面 | Entry point for writing audit-trail entries (login / change / access) to the log database (background/batch or synchronous, best-effort) |
| `IAnomalyLogWriter` | 異常日誌寫入介面 | Entry point for writing execution-anomaly entries to the log database. Separate from `IAuditLogWriter` because the two answer different questions: the audit trail records who did what to which record, an anomaly records which execution went wrong |
| `AuditEntry` | 稽核記錄基底 | Abstract base for one log row; carries the common who/when/where columns, subclasses add axis-specific columns |
| `AnomalyEntry` | 異常記錄基底 | Abstract base for an execution-anomaly row, deriving from `AuditEntry` so both share one write pipeline; carries `Kind`, elapsed time, threshold, error type and message |
| `AuditColumn` | 稽核欄位 | A name/value pair an `AuditEntry` contributes to its INSERT |
| `NullLogWriter` | 空寫入器 | No-op writer used when audit or anomaly logging is disabled; serves both `IAuditLogWriter` and `IAnomalyLogWriter` |
| `LoginAuditEntry` | 登入稽核記錄 | Entry for `st_log_login` (login / logout / failure / lockout) |
| `ChangeAuditEntry` | 異動稽核記錄 | Entry for `st_log_change` (data change, DataSet DiffGram before/after) |
| `AccessAuditEntry` | 檢視稽核記錄 | Entry for `st_log_access` (record view) |
| `ApiAnomalyEntry` | API 異常記錄 | Entry for `st_log_anomaly_api` (API error / timeout / slow) |
| `DbAnomalyEntry` | DB 異常記錄 | Entry for `st_log_anomaly_db` (DB error / timeout / slow / large-row) |
| `AuditLogOptions` | 稽核日誌選項 | Opt-in audit-log configuration (per-axis enable, background writer, thresholds) on `BackendConfiguration` |
| `AuditRuleMode` | 稽核規則三態 | Per-form switch for one audit axis: `Inherit` (defer to the deployment default), `On`, `Off`. Persisted as an integer, `Inherit` = 0 |
| `AuditRule` | 稽核規則 | One form's rule row from `st_audit_rule`: which axes are recorded for that progId, and whether its entries are marked sensitive |
| `CompanyAuditRules` | 公司稽核規則快照 | One company's whole rule table, indexed by progId. Cached per company rather than per form, because most forms carry no rule at all |
| `IAuditRuleService` | 稽核規則服務 | Access service fronting the per-company rule cache; consulted before writing a change or access entry |

### Definition Access

| English | 中文 | Description |
|---------|------|-------------|
| `IDefineAccess` | 定義存取介面 | Abstract interface for reading and storing all kinds of definition data |
| `IDefineStorage` | 定義儲存介面 | Abstract interface for definition data persistence |
| `FileDefineStorage` | 檔案定義儲存 | XML-file-based implementation of definition data read / write |

### Localization

| English | 中文 | Description |
|---------|------|-------------|
| `LanguageResource` | 語系資源 | A single language resource — one namespace × one language; holds localized text `Items` plus enum entries (`Enums`) |
| `LanguageItem` | 語系項目 | A single localized text entry (`Key` + `Value`) within a `LanguageResource` |
| `LanguageEnum` | 語系列舉 | An ordered set of code/text entries (for dropdowns, lookups) within a `LanguageResource` |
| `LanguageEnumEntry` | 語系列舉項目 | A single `Code` + `Text` pair inside a `LanguageEnum` |
| `ILanguageService` | 語系服務介面 | API for resolving localized text and enum entries by `(lang, namespace, key)`, walking the `LanguageFallback` chain: the requested culture, its parent cultures, then the deployment default language (an English culture stops at the English base text) |
| `LanguageService` | 語系服務 | Default `ILanguageService` implementation backed by `IDefineAccess.GetLanguage` and the framework cache |
| `LanguageResourceStringLocalizer<T>` | 語系資源字串本地化 | `Microsoft.Extensions.Localization.IStringLocalizer<T>` adapter over `ILanguageService` — lets Blazor / ASP.NET Core components consume language resources through the standard .NET surface. The built-in UI text of the Avalonia and Blazor heads goes through it too |
| `FormSchemaLocalizer` | 表單結構本地化 | Applies a `LanguageResource` to a cloned `FormSchema`, populating DisplayName / Caption and the `ListItems` options named by `LangEnumName` |
| `MenuLocalizer` | 選單本地化 | Resolves the caption of a menu node from the `Menu` language namespace, keyed by the node's `Id`; a key no culture declares returns the node's own `Caption` |

### Other Interfaces

| English | 中文 | Description |
|---------|------|-------------|
| `IUIControl` | UI 控制項介面 | Interface that controls UI component state by form mode |
| `ICacheDataSourceProvider` | 快取資料來源提供者介面 | Supplies the database-dependent caches with their data: each method is the load path one cache calls on a miss (session rebuild, company info, role permissions, department tree, audit rules, API keys, API key gate state, operator accounts) |

---

## 3. Database Layer (Polhem.Db)

| English | 中文 | Description |
|---------|------|-------------|
| `DbField` | 資料庫欄位 | Database column definition, including precision, scale, length, etc. |
| `SelectCommandBuilder` | 查詢命令建構器 | Builds SELECT SQL commands from a FormSchema (`Polhem.Db.Dml`) |
| `IFormCommandBuilder` | 表單命令建構器介面 | Contract for building CRUD commands from a FormSchema (`Polhem.Db.Dml`) |
| `SqlFormCommandBuilder` | SQL Server 表單命令建構器 | SQL Server implementation of `IFormCommandBuilder` (`Polhem.Db.Providers.SqlServer`) |
| `PgFormCommandBuilder` | PostgreSQL 表單命令建構器 | PostgreSQL implementation of `IFormCommandBuilder` (`Polhem.Db.Providers.PostgreSql`) |
| `MySqlFormCommandBuilder` | MySQL 表單命令建構器 | MySQL implementation of `IFormCommandBuilder` (`Polhem.Db.Providers.MySql`) |
| `OracleFormCommandBuilder` | Oracle 表單命令建構器 | Oracle implementation of `IFormCommandBuilder` (`Polhem.Db.Providers.Oracle`) |
| `SqliteFormCommandBuilder` | SQLite 表單命令建構器 | SQLite implementation of `IFormCommandBuilder` (`Polhem.Db.Providers.Sqlite`) |

---

## 4. Business Logic Layer (Polhem.Business)

| English | 中文 | Description |
|---------|------|-------------|
| `BusinessObject` | 業務邏輯物件 | Base class for all BOs; handles business logic, does not access the database directly |
| `DataSet` | 資料集 | Cross-layer DTO carrying Master-Detail data, with no business logic |

---

## 5. Repository Layer (Polhem.Repository)

| English | 中文 | Description |
|---------|------|-------------|
| `IDataFormRepository` | 資料表單 Repository 介面 | FormSchema-driven CRUD operations (auto-generated SQL) |
| `IRepositoryDatabaseRouter` | Repository 資料庫路由介面 | Resolves the physical `databaseId` for a given `DbScope` and access token. `Common` / `Log` map to fixed databaseIds; `Company` resolves via `SessionInfo.CompanyId` → `CompanyInfo.CompanyDatabaseId` |
| `IRepositoryFactory` | Repository 工廠介面 | The single entry point for every repository, on two axes. `CreateFormRepository<T>(accessToken, progId)` resolves the type bound to a progId; `Create<T>(accessToken)` names a framework repository by its interface. Reporting and batch work follow the AnyCode track — a custom repository deriving from `RepositoryBase` holds the SQL, and the business object calls it |

---

## 6. API Layer (Polhem.Api.Core, Polhem.Api.Server)

| English | 中文 | Description |
|---------|------|-------------|
| `PayloadEnvelope` | Payload 外殼 | The envelope a call's `params` and `result` carry (`format`, `value`, `type`, `codec`), from `Polhem.JsonRpc.Payload`; the JSON-RPC messages themselves come from `Polhem.JsonRpc` |
| `PolhemPayload` | Polhem payload 設定 | Builds the payload options the framework's way: MessagePack as the default codec, the framework's type names, and the compressor and encryptor `ApiPayloadOptions` names |
| `ExecFuncArgs` | 自訂函式執行參數 | Parameter object passed when invoking custom business functions |
| `ApiAccessControlAttribute` | API 存取控制屬性 | Declares the protection level and authentication requirement of API endpoints |
| `IApiAuthorizationValidator` | API 授權驗證介面 | Request authorization (API key and Bearer token), in `Polhem.Api.Server`; `AddPolhemFramework` registers the default `ApiAuthorizationValidator`, and a host replaces it by registering its own |

### Security

| English | 中文 | Description |
|---------|------|-------------|
| `ApiProtectionLevel` | API 保護等級 | API Payload protection level (`Public` / `Encoded` / `Encrypted` / `LocalOnly`), located in `Polhem.Definition.Security` |
| `ApiAccessRequirement` | API 存取授權需求 | Authentication requirement for API endpoints (`Anonymous` / `Authenticated`), located in `Polhem.Definition.Security` |
| `IPayloadEncryptor` | Payload 加密介面 | Defines payload encryption / decryption behavior, from `Polhem.JsonRpc.Payload` |
| `AesCbcHmacCryptor` | AES-CBC-HMAC 加密器 | Standard encryption implementation using AES-256-CBC + HMAC-SHA256 |
| `RsaCryptor` | RSA 加密器 | RSA asymmetric encryption implementation |
| `NoPayloadEncryptor` | 無加密器 | No-encryption implementation from `Polhem.JsonRpc.Payload`. `PolhemPayload` selects it for the encryptor name `none` (or empty) only in debug mode, and throws otherwise |

---

## 7. Caching Layer (Polhem.ObjectCaching)

| English | 中文 | Description |
|---------|------|-------------|
| `ICacheContainer` | 快取容器介面 | DI-registered container that centrally holds all cache singletons (FormSchema, TableSchema, DatabaseSettings, SessionInfo, CompanyInfo, etc.); default implementation `CacheContainerService` |
| `CacheDefineAccess` | 本機定義存取 | Implementation that accesses definition data via local cache |
| `FormSchemaCache` | 表單結構定義快取 | Cache container for `FormSchema` objects |
| `KeyObjectCache<T>` | 鍵值物件快取 | Generic base class for object caches indexed by key. Includes negative caching: `CreateInstance` returning null is recorded as a sentinel for a short TTL (default 5 min absolute), so repeated lookups of unknown keys do not re-invoke the create path |
| `ISessionInfoService` | Session 資訊服務介面 | Access wrapper around `SessionInfoCache`; populated by `Login`, removed by `Logout` |
| `ICompanyInfoService` | 公司資訊服務介面 | Access wrapper around `CompanyInfoCache`; consumed by `IRepositoryDatabaseRouter` to resolve `DbScope.Company` |

---

## 8. Connector Layer (Polhem.Api.Client)

| English | 中文 | Description |
|---------|------|-------------|
| `ClientDefineAccess` | 遠端定義存取 | Implementation that accesses definition data via the remote API |

---

## 9. Infrastructure (Polhem.Core)

| English | 中文 | Description |
|---------|------|-------------|
| `IKeyObject` | 鍵值物件介面 | Abstract interface for objects with a unique identifying key |
| `XmlCodec` | XML 序列化工具 | Static utility class for XML serialization / deserialization (`Polhem.Core.Serialization`) |
| `AesCbcHmacKeyGenerator` | AES-CBC-HMAC 金鑰產生器 | Utility class for generating AES and HMAC keys |
| `TreeNodeAttribute` | 樹狀節點屬性 | Marks the display name of a class within a tree structure |

---

## 10. Enumerations

### Field and Data Types

| English | 中文 | Values |
|---------|------|--------|
| `FieldType` | 欄位種類 | `DbField` (database field), `RelationField` (relation field), `VirtualField` (virtual field) |
| `FieldDbType` | 欄位資料庫型別 | `String`, `Integer`, `Decimal`, `DateTime`, `Date`, `Time`, `Boolean`, ... (the full list is the enum's XML documentation) |
| `ControlType` | 控制項類型 | `TextEdit`, `DropDownEdit`, `DateEdit`, `DateTimeEdit`, `TimeEdit`, `CheckEdit`, ... |
| `SingleFormMode` | 表單模式 | `View`, `Add`, `Edit` (exposed as the `FormScope.FormMode` attached property) |

### Time Semantics

The framework distinguishes four time concepts. "Time" is only ever a cover term for all four; it
never names one of them on its own.

| Term | Meaning | `FieldDbType` | Reading it | Notes |
|------|---------|---------------|-----------|-------|
| **Calendar day** | Which day | `Date` | `ValueUtilities.CDateOnly` → `DateOnly?` | Birthday, invoice date. Wall-clock; never time-zone shifted |
| **Time of day** | What time (within a day) | `Time` | `ValueUtilities.CTimeOnly` → `TimeOnly?` | Shift boundaries, opening hours. Wall-clock; never time-zone shifted |
| **Instant** | What time on which day | `DateTime` | `ValueUtilities.CDateTime` → `DateTime?` | Created-at, login timestamp. Stored as UTC, shown in the user's zone |
| **Duration** | How long | (no type yet) | — | Working hours, elapsed time. Carried as a `Decimal` (hours) for now |

The test: ask whether the value needs to know *which day*. If it does, it is an instant. If it does
not and the question is *what time*, it is a time of day. If the question is *how long*, it is a
duration.

See [Temporal Types](../database/temporal-types.md) for the cross-layer reference, and
[Time Zones](../database/datetime-timezone.md) for how instants are stored and converted.


### Query and Filter

| English | 中文 | Values |
|---------|------|--------|
| `ComparisonOperator` | 比較運算子 | `Equal`, `NotEqual`, `GreaterThan`, `LessThan`, `Like`, `In`, `Between`, ... |
| `LogicalOperator` | 邏輯運算子 | `And`, `Or` |
| `SortDirection` | 排序方向 | `Asc`, `Desc` |
| `FilterNodeKind` | 篩選節點種類 | `Condition`, `Group` |

### API and Security

| English | 中文 | Values |
|---------|------|--------|
| `ApiProtectionLevel` | API 保護等級 | `Public`, `Encoded`, `Encrypted`, `LocalOnly` |
| `ApiAccessRequirement` | API 存取授權需求 | `Anonymous` (no login), `Authenticated` (login required) |
| `PayloadFormat` | Payload 格式 | `Plain`, `Encoded` (Base64), `Encrypted` |

### Definition Type

| English | 中文 | Description |
|---------|------|-------------|
| `DefineType` | 定義資料類別 | `SystemSettings`, `DatabaseSettings`, `DbCategorySettings`, `ProgramSettings`, `MenuSettings`, `TableSchema`, `FormSchema`, `FormLayout`, `Language`, `PermissionModels`, `CurrencySettings`, `UnitSettings`, `PluginSettings` |

### Database

| English | 中文 | Description |
|---------|------|-------------|
| `DatabaseType` | 資料庫類型 | `SQLServer`, `PostgreSQL`, `MySQL`, `Oracle`, `SQLite` |
| `LoginEvent` | 登入事件 | `LoginSucceeded`, `LoginFailed`, `LockedOut`, `Logout`, `ServiceSessionCreated` (recorded in `st_log_login`) |
| `ChangeKind` | 異動類型 | `Insert`, `Update`, `Delete` (recorded in `st_log_change`) |
| `AnomalyKind` | 異常類型 | `Error`, `Timeout`, `Slow`, `LargeAffected`, `LargeResult`, `Unauthorized`, `Replay` (recorded in `st_log_anomaly_*`) |

---

## 11. System Fields

System field names are the constants of `SysFields` (`Polhem.Definition`). A table carries only the ones its schema declares, and the framework fills only some of them; the others are naming conventions:

| Field Name | 中文 | Description |
|------------|------|-------------|
| `sys_no` | 流水號 | Auto-incremented sequential number for the row, generated by the database; the primary key of a generated TableSchema |
| `sys_rowid` | 唯一識別碼 | Globally unique identifier for the row (GUID), filled when a new row is seeded (`FormRowDefaults`) |
| `sys_master_rowid` | 主檔外鍵 | The master row's `sys_rowid` (used by detail tables), filled when a new detail row is seeded |
| `sys_company_id` | 公司代號 | Business id of the company the row belongs to, added to every table of a `company` form schema. A form save stamps it with the session's company, and the form's reads, updates and deletes only reach that company's rows |
| `sys_id` | 編號 | Record number or document number, such as an order number or an employee id |
| `sys_name` | 名稱 | Name of the record, such as an employee or department name |
| `sys_insert_user_rowid` | 建立者 | `sys_rowid` of the user who created the row. A naming convention only: the framework neither fills nor filters on it |
| `sys_update_user_rowid` | 更新者 | `sys_rowid` of the user who last updated the row. A naming convention only: the framework neither fills nor filters on it |
| `sys_insert_time` | 建立時間 | Row creation timestamp, stamped by the server on save |
| `sys_update_time` | 更新時間 | Row last update timestamp, stamped by the server on save |
| `sys_valid_date` | 生效日期 | Effective start date of the row. A naming convention only: the framework neither fills nor filters on it |
| `sys_invalid_date` | 失效日期 | Expiry date of the row. A naming convention only: the framework neither fills nor filters on it |

---

## 12. Configuration Files

| File Name | 中文 | Description |
|-----------|------|-------------|
| `SystemSettings.xml` | 系統設定檔 | Global system parameters |
| `DatabaseSettings.xml` | 資料庫連線設定檔 | Database connection strings and types |
| `DbCategorySettings.xml` | 資料庫類別設定檔 | All logical database categories and the tables they contain |
| `ProgramSettings.xml` | 型別註冊表 | One flat entry per progId, mapping it to the types bound to it. `BusinessObject` binds a `FormBusinessObject` subclass (empty falls back to the framework default); `Repository` binds a `DataFormRepository` subclass (empty falls back likewise, but a name that will not load throws instead of degrading). `Actions` lists the actions the program offers; one it does not list is refused whatever the grants say, and an entry without `Actions` offers none. Holds no menu — see `MenuSettings.xml`. Server-side only |
| `MenuSettings.xml` | 選單定義檔 | The navigation menu: nested `MenuFolder` / `MenuEntry` nodes carrying caption, order and visibility. Each `MenuEntry` points at a progId registered in `ProgramSettings.xml`; `Id` is the node key and is unique across the whole tree |
| `PermissionModels.xml` | 權限模型定義檔 | The permission models: the programs that belong to each, the actions it can grant and its record-scope strategies |
| `CurrencySettings.xml` | 幣別設定檔 | Currency master: per-currency decimals and natural minor units |
| `UnitSettings.xml` | 計量單位設定檔 | Unit-of-measure master: display decimals per unit |
| `PluginSettings.xml` | 業務 plugin 綁定檔 | Business plugin bindings: which plugins each progId mounts, run in declaration order |
| `FormSchema.xml` | 表單結構定義檔 | Serialized FormSchema files for each functional program |
| `FormLayout.xml` | 表單版面配置檔 | Serialized FormLayout files for each functional program |
| `TableSchema.xml` | 資料表結構檔 | Serialized TableSchema files for each table |
| `Language.xml` | 語系資源檔 | Serialized `LanguageResource` files, one per `(lang, namespace)` pair (e.g. `Language/zh-TW/Common.Language.xml`) |

---

## 13. Frontend Layer (Polhem.UI.* / Polhem.Web.Blazor.*)

### Cross-Platform UI Common (`Polhem.UI.Core`)

`Polhem.UI.Core` is the layer every front end shares. It references `Polhem.Api.Contracts` only, so it carries no transport; the connection to a Polhem backend is in `Polhem.UI.ApiBridge` below.

| English | 中文 | Description |
|---------|------|-------------|
| `IFormApiConnector` | 表單 API 連接器介面 | The connector contract a front end uses for one form: list, lookup, new, load, save and delete, returning the response interfaces of the contracts. Declared in `Polhem.Api.Contracts` (namespace `Polhem.Api.Contracts.Form`) together with `IFormApiConnectorFactory`; the client's `FormApiConnector` implements it, and an application without a Polhem backend implements it over its own data |
| `UIServices` | UI 服務 | Static holder of the `IServiceProvider` that controls created from markup resolve their services from (`IFormApiConnectorFactory`, `IFormDefinitionSource`, `IUserContext`). A single-user head sets `Provider` once at startup; unset, the controls run on what the host sets on them. Process-wide state: **do not use it in Blazor Server** |
| `IUserContext` | 使用者情境介面 | The signed-in user as a front end sees it: `User`, `ProgramCapabilities`, `Capabilities`, `Company` and `DefaultLanguage`. With none registered, the views treat the user as anonymous and unrestricted |
| `IFormDefinitionSource` | 表單定義來源介面 | Supplies the `FormSchema`, `FormLayout`, currency and unit masters a view is built from, in the current UI culture (namespace `Polhem.UI.Core.Definitions`). `StorageDefinitionSource` reads them as stored from an `IDefineStorage`; the bridge's implementation reads them from the backend |
| `FormValueBinding` | 表單值綁定 | The form value rules every head shares (DataSet seeding, value coercion, display formatting), used by `FormDataObject` |
| `FormDataObject` | 表單資料物件 | The data object every head's form views and field editors bind to (namespace `Polhem.UI.Core.DataObjects`): carries the `DataSet`, bridges ADO.NET table events into `FieldValueChanged` / dirty tracking, runs the CRUD round trips through an `IFormApiConnector`, and exposes the buffered row-edit protocol. The head that constructs it passes the user's time zone; it does not read `UIServices` |

### API Bridge (`Polhem.UI.ApiBridge`)

`Polhem.UI.ApiBridge` connects a single-user head (desktop, browser (WASM), iOS, Android) to a Polhem backend. It references `Polhem.UI.Core` and `Polhem.Api.Client` and is UI-framework-agnostic.

| English | 中文 | Description |
|---------|------|-------------|
| `AddPolhemUIApiBridge` | API 橋接註冊擴充方法 | `IServiceCollection` extension that registers the API-backed `IFormApiConnectorFactory`, `IFormDefinitionSource` and `IUserContext`, all reading from `ClientInfo`. A head assigns the built provider to `UIServices.Provider` |
| `ClientInfo` | 用戶端資訊 | Static class that manages connection state (the head's one `PolhemApiClient`, endpoint, AccessToken, UserInfo) and exposes `SystemApiConnector` / `DefineAccess`, and its `ApiClient` hands out the form and audit-log connectors. Designed for the "one process = one user" model of the Avalonia heads and other native UI. **Do not use it in Blazor Server**, where multiple user circuits share a process |
| `IEndpointStorage` | 端點儲存介面 | Abstraction for persisting the API endpoint on the client side. The default for `ClientInfo.EndpointStorage` is `FileEndpointStorage` |
| `FileEndpointStorage` | 檔案端點儲存 | File-backed `IEndpointStorage` and `IApiKeyStorage`: keeps the endpoint in `endpoint.txt` and the API key in `apikey.txt` under `LocalApplicationData/<appName>/`. The default for both `ClientInfo.EndpointStorage` and `ClientInfo.ApiKeyStorage`; a browser (WASM) head replaces both with storage backed by the browser |
| `SupportedConnectTypes` | 支援連線類型 | Flags controlling which connection modes (`Local` / `Remote` / `Both`) the host allows during `ClientInfo.InitializeAsync`, which returns `false` when the stored endpoint is missing or unreachable so the host can show its own connection setup; declared in `Polhem.Api.Client` |

### Avalonia Control Library (`Polhem.UI.Avalonia`)

| English | 中文 | Description |
|---------|------|-------------|
| `ListView` | 清單檢視 | Avalonia `UserControl` for the list side of a form screen: loads rows, handles selection and scrolling, renders them through a `GridControl` |
| `GridControl` | 表格控件 | `ContentControl` composite (toolbar + inner `DataGrid` exposed as `InnerGrid`) driven by a `LayoutGrid`; implements `IBindTableControl`; cell rendering goes through `DataGridTemplateColumn` + `FuncDataTemplate<DataRowView>` (ADR-020) and editing follows `GridEditMode` (ADR-021) |
| Field editors（`TextEdit` / `MemoEdit` / `ButtonEdit` / `NumericEdit` / `TimeEdit` / `DateEdit` / `DateTimeEdit` / `YearMonthEdit` / `DropDownEdit` / `CheckEdit`） | 欄位編輯器 | Native-control subclasses (`StyleKeyOverride` keeps the theme) bound to one `FormDataObject` field; auto-apply `FormField` metadata (MaxLength / ListItems) |
| `FormScope` | 表單作用域 | Attached inherited properties (`DataObject` / `FormMode`): set once on a container and descendant editors with a `FieldName` bind themselves |
| `GridEditMode` | 表格編輯模式 | UI-layer editing model for `GridControl`: `InCell` (cell editing) / `EditForm` (popup row editing) |
| `RowEditPanel` / `RowEditDialog` | 列編輯面板／彈窗 | EditForm-mode editing surface built from the field editors; uses the buffered row-edit protocol (`BeginRowEdit` / `CommitRowEdit` / `CancelRowEdit`) |
| `FormView` | 表單檢視 | Avalonia single-record container: master sections + detail `GridControl`s + toolbar (New / Save / Delete); the list side is `ListView`. When the host sets only `ProgId`, it resolves `Schema`, `Layout` and `FormConnector` through `DefinitionSource` and the services registered in `UIServices.Provider`; with none registered, the host sets them itself |

### Web Frontend (`Polhem.Web.Blazor.*`)

The Blazor head is built from three kinds of package: the shared `Polhem.Web.Blazor` (the component bases, which bind the `FormDataObject` of `Polhem.UI.Core`), a UI package, `Polhem.Web.Blazor.Mud` or `Polhem.Web.Blazor.Fluent` (`FormLayoutPresenter`, the field editors, `GridControl`), and a host. The host is `Polhem.Web.Blazor.Server`, with a DI-scoped `PolhemApiClient` so each SignalR circuit carries its own AccessToken, or `Polhem.Web.Blazor.Wasm`, which runs in the browser and calls the server over HTTP.

| English | 中文 | Description |
|---------|------|-------------|
| `FormLayoutPresenter` (Razor component) | 表單版面呈現元件 | Blazor component that renders the master sections of a `FormLayout`, one field editor per field; the Avalonia head has a control of the same name |
| `AddPolhemBlazor` | Blazor 宿主註冊擴充方法 | `IServiceCollection` extension that each host package defines: `Polhem.Web.Blazor.Server` registers a DI-scoped `PolhemApiClient` per circuit, `Polhem.Web.Blazor.Wasm` the browser's remote client |

### Api Client Providers (`Polhem.Api.Client`)

| English | 中文 | Description |
|---------|------|-------------|
| `IJsonRpcTransport` | JSON-RPC 傳輸介面 | From `Polhem.JsonRpc`: how a connector reaches the backend; `Polhem.Api.Client` implements it in process and over HTTP, and the host chooses one when it creates the client |
| `PolhemApiClient` | API 用戶端 | The entry point of the client: one connection to a backend, the identity signed in over it, and the connectors that call it (`System`, `AuditLog`, `Form(progId)`) |
| `PolhemApiClient.CreateLocal` | 近端 API 用戶端 | In-process client; the frontend and backend share the same process, invoking BO methods directly (no HTTP) |
| `PolhemApiClient.CreateRemote` | 遠端 API 用戶端 | HTTP-based client; the frontend reaches the backend over JSON-RPC (required for Blazor WASM) |
