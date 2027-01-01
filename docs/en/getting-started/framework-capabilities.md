# Framework Capabilities

[繁體中文](../../zh-TW/getting-started/framework-capabilities.md) · [← Docs Index](../README.md)

> A single-page catalogue of the mechanisms Polhem provides out of the box, grouped by area. Each row is one sentence — enough to know whether the framework already covers a need, and where to read further.
>
> This page answers **"what is provided"**. It does not explain **how to use** any single mechanism; every section links to the document that does.

---

## 1. Definition Layer

The definition files under `DefinePath` drive the whole application. See [Definition Files Overview](../definitions/definition-files-overview.md) and [Architecture Overview](../architecture/architecture-overview.md).

| Mechanism | What it provides |
|-----------|------------------|
| **FormSchema** | The definition hub. One schema drives the UI, the generated SQL and the validation rules at once, so ordinary CRUD needs no code |
| **TableSchema** | The physical table: columns, types, lengths, nullability, indexes |
| **FormLayout** | How a form is arranged on screen, laying out the fields FormSchema declares |
| **`IDefineAccess`** | One server-side interface for reading and writing every definition type. Clients read definitions through the API with `ClientDefineAccess` instead |
| **ProgramSettings** | Type registry: each `progId` the deployment serves, the actions it offers, and its business object and repository. Server-side only |
| **MenuSettings** | Navigation menu: groups, ordering, captions and visibility, each item pointing at a `progId` |
| **Startup settings** | SystemSettings is read first (`SystemSettingsLoader`), because its key settings decrypt the database passwords in DatabaseSettings; DbCategorySettings registers which tables belong to each database category |
| **FormRule** | Declarative pre-save / pre-delete validation, written inside the FormSchema |
| **Expression engine** | DynamicExpresso evaluates computed fields and rules; `IExpressionEvaluator` keeps the engine swappable. See [Expressions and Rules](../definitions/expression-rules.md) |
| **Master-detail** | Child tables linked through `sys_master_rowid`, written together in a single `Save` |
| **Lookup relations** | A field declares its relation target and field mappings; the picker query and value propagation come for free |
| **List query conditions** | `QueryFields` names the fields a list offers; users add conditions one row at a time in the Avalonia and Blazor lists, and the panel can be hosted in other views. See [List Query Conditions](../guides/list-query-conditions.md) |
| **PluginSettings** | Which business plugins are attached to each `progId`, each declaring the one stage it runs at, executed in declaration order |

## 2. Data Access

See [FormSchema-Driven Database Access](../definitions/formschema-data-access.md), [Database Settings Guide](../database/database-settings-guide.md) and [Database Dialect Differences](../database/database-dialect-differences.md).

| Mechanism | What it provides |
|-----------|------------------|
| **DbAccess** | The data access core: sync and async execution, batches, DataTable updates |
| **DbCommandSpec** | `{0}` placeholder statements parameterised by the framework, so no call site concatenates SQL |
| **FormSchema-driven SQL** | SQL generated at runtime from the FormSchema — no ORM, no generated entity classes |
| **Database dialects** | SQL Server, PostgreSQL, MySQL, Oracle and SQLite providers, each with its own DDL and parameter rules |
| **Category routing** | `common` / `company` / `log` scopes decide which physical database a table lands in |
| **Database password encryption** | The passwords in DatabaseSettings are stored encrypted (`enc:`) with `ConfigEncryptionKey`, which the master key protects; the rest of the connection string stays plain |
| **Schema upgrade** | diff → plan → execute pipeline with automatic ALTER-vs-rebuild decisions and dry runs. See [Database Schema Upgrade](../database/database-schema-upgrade.md) |
| **Paging, sorting, filtering** | `PagingInfo`, `SortField` and a `FilterNode` condition tree supporting nested AND / OR groups |
| **Numeric rounding policy** | Round-then-sum: computed numeric fields are rounded per row by their `NumberKind`, so a total summed from the rounded rows matches them |
| **Connection scope** | `DbAccess` opens and closes a connection for each call, or runs every call on a connection the caller passes in |
| **Anomaly detection** | `DbAccess` records failed commands and commands over the configured thresholds (execution time, rows read, rows affected) to the database anomaly log |
| **Two-track repositories** | CRUD comes from `DataFormRepository` driven by the FormSchema; reports and batch work go to a hand-written repository |

## 3. Business Layer

See [End-to-End Development Cookbook](../guides/development-cookbook.md) and [API ↔ BO Contract Design](../api/api-bo-contract-design.md).

| Mechanism | What it provides |
|-----------|------------------|
| **BO axes** | System (framework-wide), Form (one instance per `progId`) and AuditLog (audit queries) |
| **`FormBusinessObject`** | Default CRUD surface: `GetList`, `GetData`, `GetNewData`, `Save`, `Delete`, `GetLookup`, and `FieldValueChange` for a field that asks the server when its value changes |
| **`IBusinessObjectFactory`** | Resolves a business object by `progId`, falling back to the framework default when none is bound. The fallback does not open the form: a `progId` that ProgramSettings does not register with its `Actions` is refused for every CRUD call |
| **ExecFunc** | Generic dispatch for host-defined methods called by name, with an anonymous variant for flows such as self-registration |
| **`FormBusinessPlugin`** | Hook points around the save and delete pipeline; one class binds to one stage, chained in declaration order |
| **GlobalEvents** | Process-wide events; today `DatabaseSettingsChanged`, raised when the database settings are reloaded, which the connection manager listens to |

## 4. API and Transport

See [JSON-RPC Frontend Integration](../api/jsonrpc-frontend-integration.md) and [API Method Reference](../api/api-method-reference.md).

| Mechanism | What it provides |
|-----------|------------------|
| **JSON-RPC 2.0** | A single POST endpoint; the `method` field is `progId.action` |
| **PayloadFormat** | Plain, Encoded and Encrypted payload modes, chosen by the caller per call; a method's `[ApiAccessControl]` protection level sets the minimum it accepts |
| **Payload pipeline** | Serialize → compress → encrypt (the request's codec, MessagePack when it declares none; Gzip; AES-CBC-HMAC), in that order, reversed on the way back |
| **Connectors** | `SystemApiConnector`, `FormApiConnector` and `AuditLogApiConnector` are the client-side entry points |
| **Connect types** | The same client code runs against an in-process backend or a remote HTTP one; call sites do not change |
| **Three-tier contracts** | Contract interface, wire DTO and BO args/result, all derivable from the action name |
| **Wire contracts** | Wire types register their MessagePack formatters explicitly, so payloads work on runtimes without dynamic code (iOS AOT) |
| **Time zone at the wire** | Conversion happens at the payload boundary; storage stays UTC. See [Time Zone Handling](../database/datetime-timezone.md) |
| **JS frontend surface** | Non-.NET frontends call the same methods with Plain JSON. `GetFormSchema`, `GetFormLayout` and `GetLanguage` return the stored definition as an XML string, for every client |

## 5. Session and Authentication

| Mechanism | What it provides |
|-----------|------------------|
| **Session and access token** | GUID tokens with an expiry; `st_session` keeps the session state under a hash of the token (`AccessTokenHasher`), never the token itself |
| **Login** | Verifies a company, user id and password, and returns an access token for that company and the session's API encryption key |
| **CreateSession** | Issues a token for a given user *without* verifying credentials, for trusted background jobs; local calls without an access token only, and only for the accounts the host lists |
| **Login attempt tracking** | The default `LoginAttemptTracker` locks an account for a while after repeated failed sign-ins; a host can register its own `ILoginAttemptTracker` |
| **API keys** | Identify the calling application, not the user: only the hash is stored, the plaintext is returned once, and keys can be disabled or expired. See [API Key Management](../security/api-key-management.md) |
| **Deployment authorization** | Governs what belongs to the installation (API keys, the database anomaly log, the sign-in and API anomaly logs across companies, operator accounts, definitions, database upgrades, companies and tenants) separately from any company permission; only a deployment operator holds it, an account in common that signs in with `OperatorLogin` and belongs to no company. The host manages these accounts with `db operator` |
| **Operator console** | Pages of the Avalonia and Blazor shells where an operator manages companies, tenants and API keys and reads the logs of the installation; the Blazor Server shell also manages the identity providers operators sign in with |

## 6. Security and Cryptography

| Mechanism | What it provides |
|-----------|------------------|
| **`[ApiAccessControl]`** | Declares protection level and authentication requirement per method, plus a local-only tier |
| **Master key provider** | `IMasterKeyProvider` reads the master key from an environment variable (the default), a file or a store the host plugs in; the key decrypts the keys `SystemSettings` stores, such as `ConfigEncryptionKey` |
| **AES-CBC-HMAC** | AES-256-CBC with HMAC-SHA256, a fresh random IV per operation and constant-time comparison |
| **Password hashing** | `PasswordHasher` for credential storage and verification |
| **API encryption key providers** | Static, dynamic and derived strategies decide which payload key a client receives |
| **Sensitive fields** | `SensitiveCategory` lets the UI hide or lock a field the user has no permission for (UX only, not enforced on the server); `ProtectedFields` lists columns such as the password hash that the FormSchema-driven data path refuses to read, write, filter or sort on |

## 7. Permission and Authorization

See [Permission & Authorization](../security/permission-authorization.md).

| Mechanism | What it provides |
|-----------|------------------|
| **Two-layer model** | An action gate decides whether an operation is allowed; record scope decides which rows are visible |
| **PermissionModels** | Registry of permission models, their actions and their record-scope strategies |
| **Role and grant tables** | `st_role`, `st_role_grant` and `st_user_role` carry roles and their grants |
| **Administration forms** | The `User`, `Role` and `PermissionModel` forms let each company maintain its own accounts, roles and permission models at run time |
| **`FormField.ScopeRole`** | Marks the scoping column; reads are filtered automatically and writes re-query authoritatively on the server |
| **Field capability resolution** | `ElementCapabilityResolver` turns permissions into per-field readable / writable / hidden states for the UI |

## 8. Multi-Tenancy and Customization

See [Tenant Customization](../definitions/customization.md).

| Mechanism | What it provides |
|-----------|------------------|
| **Company scope** | Each company has its own settings, and a database of its own or one shared with other companies, whose rows are separated by `sys_company_id` ([Database Settings §5.5](../database/database-settings-guide.md#55-companies-sharing-a-company-database)); a session belongs to the company it signed in to |
| **Company group** | A tenant can have a head company, which lets its accounts into the tenant's other companies; a deployment serves one tenant or several, kept apart; each of them can disable the access and assigns the roles ([Database Settings §5.6](../database/database-settings-guide.md#56-tenants-and-company-groups)) |
| **Customize overlay** | Per-tenant overrides for FormLayout, LanguageResource, ProgramSettings, MenuSettings and PluginSettings, without forking the base definitions |
| **Department tree** | Per-company organisational hierarchy exposed as a typed tree |
| **Employee context** | The employee record and department behind the current user, resolved at sign-in and kept on the session for record-scope filtering |

## 9. Localization and Formatting

| Mechanism | What it provides |
|-----------|------------------|
| **LanguageResource** | One file per (language × namespace) carrying captions and messages |
| **`FormSchemaLocalizer`** | Localizes form and field captions on the client (`FormDefinitionLoader`), in the UI language; the server serves definitions as stored |
| **LanguageEnum** | Localized enumeration entries backing drop-down lists |
| **`LanguageResourceStringLocalizer`** | An `IStringLocalizer` over language resources; the built-in Avalonia and Blazor UI text goes through it, and application code can use it too |
| **`MenuLocalizer`** | Localizes menu captions |
| **User messages** | Framework messages meant for end users carry a key (`UserMessageException`), resolved in the session's culture |
| **Time zone** | Stored as UTC, converted at the boundary, with a per-user time zone setting. See [Time Zone Handling](../database/datetime-timezone.md) |
| **Currency and unit masters** | `CurrencySettings` and `UnitSettings` define decimal places per currency and per unit of measure |
| **Number format resolution** | Decimal places per numeric kind, resolved from the currency, the unit or the company, applied when values are computed and displayed |
| **Cash rounding** | Rounds a document's payable amount to the currency's cash-rounding unit, which a company can override per currency |

## 10. Caching

| Mechanism | What it provides |
|-----------|------------------|
| **ObjectCache / KeyObjectCache** | Single-object and keyed caches for definitions and database-backed data |
| **`CacheDefineAccess`** | Caches definition files process-wide; cached instances are shared and must not be mutated |
| **Cache notify** | Invalidation broadcast through `st_cache_notify` reaches every process without waiting for expiry |
| **Single flight** | Concurrent loads of the same key collapse into one, avoiding cache stampedes |
| **`ICacheDataSourceProvider`** | The seam for caches whose source is a database query rather than a definition file |

## 11. Audit, Diagnostics and Tooling

| Mechanism | What it provides |
|-----------|------------------|
| **Audit streams** | Login events, data access, data changes (before/after diffgram) and anomalies (API and database) |
| **AuditLog business object** | Query API over the audit streams, with both detail listings and aggregates |
| **Polhem.Analyzers** | Build-time diagnostics shipped with the packages, so convention violations are reported when the project builds. See [Analyzer Rules](../reference/analyzer-rules.md) |
| **UI control families** | Avalonia (schema-driven native control subclasses, grid, lookup dialogs) and Blazor, on MudBlazor (`Polhem.Web.Blazor.Mud`), hosted by Blazor Server (`Polhem.Web.Blazor.Server`) or Blazor WebAssembly (`Polhem.Web.Blazor.Wasm`) |
| **Form drafting from documents** | DefineEditor drafts a form from a PDF, a Word document or photos in a conversation with Claude, then imports it like an Excel workbook (`Polhem.Definition.Drafting`, `Polhem.AI.Claude`). See [Drafting Forms from Documents](../guides/document-form-drafting.md) |
| **`ClientDefineAccess`** | Clients read definitions through the API and cache them, never touching the file system |
| **Client storage seams** | `IEndpointStorage` and `IApiKeyStorage` let each head persist endpoints and keys the way its platform allows |
