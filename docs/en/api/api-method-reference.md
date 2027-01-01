# API Method Reference

[繁體中文](../../zh-TW/api/api-method-reference.md) · [← Docs Index](../README.md)

This is the single-page reference of every public BO method exposed through
JSON-RPC, grouped by BO axis. Each row lists the method's wire-level
[contract interface](api-bo-contract-design.md), BO-level Args / Result types,
`[ApiAccessControl]` settings, and a one-line purpose summary.

> **Source of truth.** The reference is kept in sync with the BO source files by
> `BoApiSurfaceTests` (in `tests/Polhem.Business.UnitTests/`): it compares the
> method, Protection and Auth of every row below, and the replay protection list,
> with the `[ApiAccessControl]` declarations in `Polhem.Business`. Adding or
> modifying a method requires updating both this document and the test baseline;
> the test fails otherwise. The Purpose column and the prose are not checked.

> Looking for which `progId`s are reserved by the framework? See [Framework-Reserved Names](../reference/framework-reserved-names.md).

## Reading the columns

| Column | Meaning |
|--------|---------|
| **Method** | The JSON-RPC `method` field — `progId.action`. Listed action constants live in `SystemActions` / `FormActions` / `AuditLogActions`. |
| **Protection** | `[ApiAccessControl]` first arg. The values and what each one means are on `ApiProtectionLevel` — see [`src/Polhem.Definition/Security/ApiProtectionLevel.cs`](../../../src/Polhem.Definition/Security/ApiProtectionLevel.cs). Note the table below uses `LocalOnly` as well as the transport levels. |
| **Auth** | `[ApiAccessControl]` second arg — see [`src/Polhem.Definition/Security/ApiAccessRequirement.cs`](../../../src/Polhem.Definition/Security/ApiAccessRequirement.cs). |
| **Purpose** | One-line summary; see XML doc on the BO method for full detail. |

### Replay protection

These methods additionally declare `ReplayProtection = UniqueSequence`: each call must carry a
sequence number the session has not used before, or the server answers `-32005 ReplayRejected`.
The check applies when the host switches the wire frame on (`RequireFrame` in `AddPolhemPayload`, off
by default). A remote call from a signed-in session is then accepted only as Encrypted: a Plain or
Encoded call is refused with `-32602 InvalidParams`, so the client session needs an encryption key
and the client must write the wire frame. polhem-connector-js does not write the frame, so a browser
client built on it cannot call these methods while the frame is on. In-process calls are not checked.
The XML doc on `ApiReplayProtection` explains why the other formats cannot be protected.

- `AddCompany`
- `AddTenant`
- `ChangeOperatorPassword`
- `ChangePassword`
- `CreateApiKey`
- `Delete`
- `ExecFunc`
- `RenameCompany`
- `RenameTenant`
- `ResetUserPassword`
- `Save`
- `SaveIdentityProvider`
- `SetApiKeyEnabled`
- `SetApiKeyExpiry`
- `SetCompanyAccess`
- `SetCompanyEnabled`
- `SetCompanyTenant`
- `SetGroupAccountEnabled`
- `SetIdentityProviderEnabled`
- `SetTenantHeadCompany`
- `UnlinkOperatorIdentity`

### Naming convention (Contract / Args / Result derivable from action)

For any `<Action>` listed below, the contract / BO types follow a fixed pattern:

- **Wire contract**: `Polhem.Api.Contracts.<Axis>.I<Action>Request` / `I<Action>Response`
- **Wire DTO**: `Polhem.Api.Core.Messages.<Axis>.<Action>Request` / `<Action>Response`
- **BO Args / Result**: `Polhem.Business.<Axis>.<Action>Args` / `<Action>Result`

`<Axis>` is `System`, `Form` or `AuditLog`. The base-axis `ExecFunc` types sit in
the root of each namespace (`Polhem.Api.Contracts.IExecFuncRequest`,
`Polhem.Api.Core.Messages.ExecFuncRequest`, `Polhem.Business.ExecFuncArgs`).

E.g. `GetLanguage` → `IGetLanguageRequest` / `IGetLanguageResponse` /
`GetLanguageArgs` / `GetLanguageResult`, all in the `System` axis. Use IDE
"Go to symbol" to jump to any of these from the action name; no need to list
them in the tables.

**The request side follows this pattern with the exceptions below; the response side
does not follow it.** The exceptions reuse the types of the action they extend:
`ExecFuncAnonymous` takes `ExecFuncArgs` / `ExecFuncRequest`,
`GetCustomizeFormLayout` takes `GetFormLayoutArgs`, and `GetCustomizeLanguage`
takes `GetLanguageArgs` (with the matching results). Where several actions return
the same shape, they share one response type rather than each declaring an
identical copy. On the audit-log axis every action does: the list queries
(`GetChangeLog`, `GetLoginLog`, `GetAccessLog`, `GetApiAnomalyLog`,
`GetDbAnomalyLog`, `GetCrossCompanyLoginLog` and
`GetCrossCompanyApiAnomalyLog`) return `AuditLogListResponse` / `AuditLogListResult`, and the
aggregates (`GetApiAnomalySummary`, `GetDbAnomalySummary` and `GetTopApiMethods`)
return `AuditLogAggregateResponse` / `AuditLogAggregateResult`, so only
`GetChangeDetail` has a response type named after its action. Look the types up
from the BO method signature when in doubt.

## Axis: Base (`BusinessObject`)

Methods defined on the base class — every BO axis inherits them.

| Method | Protection | Auth | Purpose |
|--------|------------|------|---------|
| `ExecFunc` | Public | Authenticated | Generic dispatch to a host-defined custom method, by name. |
| `ExecFuncAnonymous` | Public | Anonymous | Same as `ExecFunc` but pre-login (e.g. registration flows). |

## Axis: System (`SystemBusinessObject`)

Singleton system-level BO, accessed as `System.<action>` over the wire.

| Method | Protection | Auth | Purpose |
|--------|------------|------|---------|
| `Ping` | Public | Anonymous | Liveness probe; round-trips a server timestamp. |
| `GetCommonConfiguration` | Public | Anonymous | Returns the server's `CommonConfiguration` as XML (payload options, debug flag, default language …). |
| `Login` | Public | Anonymous | Signs an account in to one company and binds the session to it; returns the access token, the RSA-encrypted session encryption key, the user's time zone and culture, the company, and the capability snapshot of section 6 of [Permission Authorization](../security/permission-authorization.md). The account must belong to the company or hold an enabled grant to it; an unknown or disabled company answers with the same error as a wrong password. To work in another company, sign in again. |
| `CreateSession` | LocalOnly | Anonymous | Issues a session in a company for a given user id **without checking credentials** — that is what separates it from `Login`. Trusted-caller operation: a remote call and a call with an access token are rejected, and so is an account the host does not list in `Polhem:ServiceSessions`. |
| `Logout` | Public | Authenticated | Destroys the current session. Other servers over the same database refuse it after their next cache-notify poll. |
| `OperatorLogin` | Public | Anonymous | Signs a deployment operator in with an id and a password, without a company; returns the access token, the RSA-encrypted session encryption key, and the operator's name, time zone and culture. It reads only `st_operator`: a company account does not sign in here, and an operator account does not sign in through `Login`. The session holds deployment authorization and no company. |
| `ChangeOperatorPassword` | Encrypted | Authenticated | Changes the signed-in operator's own password after checking the current one, and ends that operator's other sessions; the calling one stays signed in. Wrong current passwords count towards a lockout of their own. Any session that is not an operator's is refused. |
| `ChangePassword` | Encoded | Authenticated | Changes the signed-in company account's own password after checking the current one, and ends that account's other sessions; the calling one stays signed in. Wrong current passwords count towards a lockout of their own. An operator's session is refused. The API client encrypts the call whenever it has a session key; a WebAssembly client has none and relies on HTTPS, as at sign-in. |
| `AddOperator` | LocalOnly | Authenticated | Creates a deployment operator account; the host's `db operator add` runs it. A client needs an operator's session, in process only; remote calls are rejected. |
| `DisableOperator` | LocalOnly | Authenticated | Disables an operator account and ends its sessions; the host's `db operator disable` runs it. A client needs an operator's session, in process only; remote calls are rejected. |
| `ResetOperatorPassword` | LocalOnly | Authenticated | Sets a new password on an operator account, enables it, ends its sessions and unlinks its external identities; the host's `db operator reset` runs it. A client needs an operator's session, in process only; remote calls are rejected. |
| `ListSignInProviders` | Public | Anonymous | Returns the id and name of each enabled external identity provider, which the sign-in page shows before anyone signs in, and the address that starts a sign-in. Both are empty when the host does not register external sign-in ([External sign-in of operators](../security/permission-authorization.md#external-sign-in-of-operators)). |
| `OperatorExternalLogin` | Public | Anonymous | Redeems the one-time code of an external sign-in. For an identity linked to an operator it returns the same session as `OperatorLogin`; for one that is not linked it returns a ticket instead, which `LinkOperatorIdentity` takes, and no session. Any other outcome gives one and the same error, and the sign-in log says which. |
| `LinkOperatorIdentity` | Public | Anonymous | Links the identity behind a ticket to an operator account after checking the account's id and password, and signs the operator in. A wrong password counts towards the lockout of `OperatorLogin` and leaves the ticket usable until it expires. |
| `ListOperatorIdentities` | Encrypted | Authenticated | Lists the external identities linked to the signed-in operator. |
| `UnlinkOperatorIdentity` | Encrypted | Authenticated | Removes one of the signed-in operator's identities after checking the current password, and ends that operator's other sessions; the calling one stays signed in. |
| `GetOperatorIdentities` | LocalOnly | Authenticated | Lists the external identities of an operator account; the host's `db operator identities` runs it. A client needs an operator's session, in process only; remote calls are rejected. |
| `UnlinkOperatorIdentities` | LocalOnly | Authenticated | Removes every external identity of an operator account and ends its sessions; the host's `db operator unlink` runs it. A client needs an operator's session, in process only; remote calls are rejected. |
| `ListIdentityProviders` | Encrypted | Authenticated | Lists the external identity providers, disabled ones included. It says whether each has a client secret, never what it is. For a deployment operator's session only. |
| `SaveIdentityProvider` | Encrypted | Authenticated | Adds an identity provider or changes one. The client secret is stored encrypted; an empty one keeps the stored secret, except when the address changes. Changing the address or the client id while identities are linked saves nothing until the caller confirms it. It does not enable or disable a provider that exists. For a deployment operator's session only. |
| `SetIdentityProviderEnabled` | Encrypted | Authenticated | Enables or disables an identity provider. A disabled one signs nobody in; existing sessions go on, and the links stay. For a deployment operator's session only. |
| `TestIdentityProvider` | Encrypted | Authenticated | Reads the discovery document at a provider address and compares its issuer with the address. It sends no client id or secret. For a deployment operator's session only. |
| `GetDefine` | Public | Authenticated | Returns any definition type as XML, as stored (the menu with the session tenant's overlay applied). A remote caller may read only the types clients need to render forms and menus — `FormSchema`, `FormLayout`, `Language`, `MenuSettings`, `CurrencySettings`, `UnitSettings`; every other type is refused remotely. In process, a company's session reads only the same types; an operator's session reads any type. |
| `SaveDefine` | LocalOnly | Authenticated | Persists definition data via XML envelope; invalidates the matching cache slot. Writing definitions is a deployment-time operation, so remote callers are rejected outright — read them with `GetDefine`. In process it needs an operator's session; a company's session is refused. |
| `GetCustomizePluginSettings` | LocalOnly | Authenticated | Reads one tenant's business plugin bindings as XML; an empty string when the tenant declares none. Local-only for the same reason as `SaveCustomizePluginSettings`. In process it needs an operator's session; a company's session is refused. |
| `SaveCustomizePluginSettings` | LocalOnly | Authenticated | Stores one tenant's business plugin bindings, replacing them outright. Every bound type is validated before anything is written — it must load, derive from `FormBusinessPlugin`, and override exactly the stage its binding declares — and one bad entry rejects the whole definition. These bindings decide which code runs inside the save and delete pipelines, so remote callers are rejected outright. In process it needs an operator's session; a company's session is refused. |
| `CreateApiKey` | Encrypted | Authenticated | Issues an API key and returns the complete plaintext key **once** — only a hash is stored, so it cannot be shown again. A key belongs to the installation, not to a company, so the caller needs deployment authorization (`IDeploymentAuthorizationService`), in process as well; only a deployment operator's session (`OperatorLogin`) holds it, an account of a company never does, and being merely authenticated is not enough. The first operator account comes from the host's `db operator add`. |
| `ListApiKeys` | Encrypted | Authenticated | Lists the issued API keys, enabled and disabled alike, as summaries carrying **no credential material** — the stored hash never leaves the server. Same gate as `CreateApiKey`. |
| `SetApiKeyEnabled` | Encrypted | Authenticated | Enables or disables an issued key. Disabling is the revocation path and takes effect **immediately** across every server process, not when a cache lapses. Same gate as `CreateApiKey`. |
| `SetApiKeyExpiry` | Encrypted | Authenticated | Sets or clears a key's expiry. A past time is accepted here (retiring a live key), unlike on `CreateApiKey`. Same gate as `CreateApiKey`. |
| `ListCompanies` | Encrypted | Authenticated | Lists every company, disabled ones included, each with its tenant and whether it is that tenant's head company, with `IsMultiTenant` and the databases a new company may use. Only a deployment operator's session may call it; an account of a company never can. |
| `AddCompany` | Encrypted | Authenticated | Adds a company with its first administrator, who gets the `Administrator` role. With `IsMultiTenant` it must name an existing tenant (`TenantId`); otherwise the company joins the only one. The company is listed as disabled until its administrator is written, and is removed again when that fails, so repeating the call completes the setup. When the server stops in between, the company stays disabled: run `db seed-admin` for it, then enable it. The password is stored hashed and appears in no log or audit entry. The company gets the currency `USD`; use `db seed-admin --currency` on the host for another. Same gate as `ListCompanies`. |
| `RenameCompany` | Encrypted | Authenticated | Changes a company's name. Its id and database cannot be changed. Same gate as `ListCompanies`. |
| `SetCompanyEnabled` | Encrypted | Authenticated | Enables or disables a company. Disabling refuses sign-in and ends every session of the company: at once on this server, on the others once they poll. Disabling the head company of a group also ends the sessions of its accounts in the other companies. Same gate as `ListCompanies`. |
| `ListTenants` | Encrypted | Authenticated | Lists the tenants with their name, head company and number of companies. Same gate as `ListCompanies`. |
| `AddTenant` | Encrypted | Authenticated | Adds a tenant without companies. Its id cannot be changed afterwards, and it cannot be deleted. Refused unless `IsMultiTenant` is set. Same gate as `ListCompanies`. |
| `RenameTenant` | Encrypted | Authenticated | Changes a tenant's name. Same gate as `ListCompanies`. |
| `SetTenantHeadCompany` | Encrypted | Authenticated | Names the head company of a tenant, or none with an empty id. The company must belong to the tenant. Refused while the present or the new head company has granted an account to another company, disabled grants included, and while their database cannot be read. Same gate as `ListCompanies`. |
| `SetCompanyTenant` | Encrypted | Authenticated | Moves a company to another tenant. Refused for the head company of its tenant, while an account of a head company is granted to the company, disabled grants included, and while that head company's database cannot be read. Refused unless `IsMultiTenant` is set. Same gate as `ListCompanies`. |
| `GetFormSchema` | Public | Authenticated | Returns one `FormSchema` as XML, as stored — no localization, no customization overlay. |
| `GetFormLayout` | Public | Authenticated | Returns the base-layer `FormLayout` as XML, as stored; an empty string when none is stored. |
| `GetDepartmentTree` | Public | Authenticated | Returns the current company's department tree (per-company org hierarchy) as a typed object (JSON / MessagePack); `null` when the session has no company. |
| `GetLanguage` | Public | Authenticated | Returns the `LanguageResource` for one `(Lang, Namespace)` pair as XML, as stored; an empty string when none is stored. |
| `GetCustomizeFormLayout` | Public | Authenticated | Returns the session tenant's `FormLayout` override as XML, or an empty string when the tenant declares none. The customize code comes from the session, never from the caller. |
| `GetCustomizeLanguage` | Public | Authenticated | Returns the session tenant's `LanguageResource` override as XML, or an empty string when the tenant declares none. |

> **Definitions travel as stored XML.** `GetFormSchema`, `GetFormLayout` and
> `GetLanguage` are per-type entry points that return the same XML `GetDefine`
> returns for that type, and they work on every payload format and codec.
> Localization and the customization layer are the caller's job: the
> `GetCustomize*` methods return the tenant layer, and `FormSchemaLocalizer` and
> `CustomizeOverlay` (both in `Polhem.Definition`) apply them, on the server and
> on every client alike.

## Axis: Form (`FormBusinessObject`)

Per-program BO instance, accessed as `<progId>.<action>` over the wire
(e.g. `Employee.GetList`, `Order.Save`).

| Method | Protection | Auth | Purpose |
|--------|------------|------|---------|
| `GetList` | Public | Authenticated | Master-table list query; supports `Filter` / `Sort` / `Paging`. Filter and sort fields must be declared by the form's table, and protected fields are refused. Without `Paging` the call returns the first page of `PagingOptions.MaxPageSize` rows, and the result's `Paging.HasMore` says whether rows were left out. Applies the caller's `Read` record scope. |
| `GetLookup` | Public | Authenticated | Lookup candidate rows for picker windows; projection is server-resolved from `FormSchema.LookupFields` (fallback `sys_id` / `sys_name`, always prefixed with `sys_rowid`). `SearchText` matches string-typed lookup fields; default paging applies when omitted. Rows are ordered by the first sortable lookup field. Intentionally not gated by the form's `Read` action permission, but the candidates are limited to the caller's `Read` record scope (a caller with no `Read` grant on the form's permission model sees none); a BO opts out by overriding `LookupAppliesRecordScope`. |
| `GetNewData` | Public | Authenticated | Returns a blank `DataSet` skeleton with FormSchema defaults + server-issued `sys_rowid`. |
| `GetData` | Public | Authenticated | Loads one master row (and its details) by `RowId`. |
| `Save` | Public | Authenticated | Persists a `DataSet` by dispatching INSERT / UPDATE / DELETE per row's `RowState`. |
| `Delete` | Public | Authenticated | Deletes one master row directly by `RowId`. |
| `FieldValueChange` | Public | Authenticated | Called when the user changes a field marked `FormField.ValueChangeCallback`; returns the values to write into other fields of the same row (`Values`) and the messages to show on its fields (`Errors` / `Warnings`). Requires `Create` or `Update` on the form's permission model. A relation field fills its mapping destinations from the related form, read under that form's lookup rules (`GetLookupFilter` and the `Read` record scope); a BO overrides the method for anything else. Values it returns never call back again. |
| `GetUserQueries` | Public | Authenticated | Lists the user queries the caller can apply on the form (their own first, then the ones other users share) as a `DataTable`, with the caller's default (`DefaultRowId`). Requires `Read`. |
| `SaveUserQuery` | Public | Authenticated | Saves a new user query (`RowId` empty) or overwrites one; only its creator may overwrite, rename or share it. The `Criteria` text is the front end's and is stored as given. Requires `Read`. |
| `DeleteUserQuery` | Public | Authenticated | Deletes a user query its creator owns, and clears it as anyone's default. Requires `Read`. |
| `SetDefaultUserQuery` | Public | Authenticated | Sets the caller's own default user query for the form, which may be one another user shares; an empty `RowId` clears it. Requires `Read`. |

### Account maintenance (`UserBusinessObject`)

The reserved `User` form has the actions below besides the ones above, called as `User.<Action>`. It refuses
`Delete`: an account is disabled, never deleted.

| Method | Protection | Auth | Purpose |
|--------|------------|------|---------|
| `ResetUserPassword` | Encoded | Authenticated | Sets a new password on an account the caller's company owns, and ends that account's sessions in the company and in every company it was let into. Requires `Update` on the `User` permission model, and the account must be in the caller's record scope. The payload protection is that of `System.ChangePassword`. |
| `GetCompanyAccess` | Encoded | Authenticated | Head company only: lists the companies of the group with their names and whether an account may enter them, and nothing else about them. Requires `Update` on the `User` permission model, and the account must be one the head company owns, in the caller's record scope. |
| `SetCompanyAccess` | Encoded | Authenticated | Head company only: lets such an account into companies and shuts it out of others. Shutting it out removes its roles in that company and ends its sessions there. It does not turn on again an access the company turned off. Refused when the login id is taken in a company. Same requirements as `GetCompanyAccess`. |
| `GetGroupAccounts` | Encoded | Authenticated | For the other companies of the group: lists the head-company accounts let into the caller's company, with their roles there. Requires `Read` on the `User` permission model; a caller with a restricted record scope gets none. |
| `SetGroupAccountEnabled` | Encoded | Authenticated | For the other companies of the group: turns such an account's access to the caller's company off or on. Turning it off ends its sessions there and keeps its roles. Requires `Update` on the `User` permission model and an unrestricted record scope. |

The four company access actions answer only in a company group, whether its companies share a database or not. Elsewhere they
are refused with the reason, and a stored grant lets nobody in.

## Axis: Audit Log (`AuditLogBusinessObject`)

Read-only queries over the `st_log_*` audit tables (the *read* side of the audit trail; the write side is the side-effects below). Dispatched as `AuditLog.<action>`. The company-scoped actions are gated behind the `AuditLog` permission model (a `Read` grant is required) so a general user cannot read another's trail, and results are scoped to the caller's current company. `GetDbAnomalyLog`, `GetDbAnomalySummary`, `GetCrossCompanyLoginLog`, `GetCrossCompanyApiAnomalyLog` and `GetAuditCompanies` are not scoped to a company and require deployment authorization (`IDeploymentAuthorizationService`) instead, for local calls too; the framework grants it only to an operator's session (`System.OperatorLogin`).

The change axis uses a **list / detail** split: `GetChangeLog` returns lightweight event *headers* (paged `DataTable`, no DiffGram); the DiffGram is restored on demand per event via `GetChangeDetail`.

| Method | Protection | Auth | Purpose |
|--------|------------|------|---------|
| `GetChangeLog` | Encrypted | Authenticated | A filtered, paged list of `st_log_change` event headers (typed filter: time range / user / progId / rowKey / change-kind). Typical uses: a form's changes over a period (`ProgId` + time range), a user's changes over a period (`UserId` + time range), or one record's history (`ProgId` + `RowKey`). Returns a header `DataTable` + `PagingInfo`. |
| `GetChangeDetail` | Encrypted | Authenticated | One change event's `changes_xml` restored server-side, keyed by the event's `SysRowId`: `Fields` holds structured field-level before/after values, and `DataSet` holds the change with its master and detail tables — added rows for an insert, modified rows with their original values for an update, the pre-delete record for a delete. `DataSet` is `null` for events recorded before the payload carried its own schema. |
| `GetLoginLog` | Encrypted | Authenticated | Filtered, paged list of `st_log_login` event headers (time / user / event). Returns a header `DataTable` + `PagingInfo`. |
| `GetAccessLog` | Encrypted | Authenticated | Filtered, paged list of `st_log_access` record-view headers (time / user / progId / rowKey). Returns a header `DataTable` + `PagingInfo`. |
| `GetApiAnomalyLog` | Encrypted | Authenticated | Filtered, paged list of `st_log_anomaly_api` headers (time / user / method / anomaly-kind). Returns a header `DataTable` + `PagingInfo`. |
| `GetDbAnomalyLog` | Encrypted | Authenticated | Filtered, paged list of `st_log_anomaly_db` headers (time / databaseId / anomaly-kind). A cross-company infrastructure view (`st_log_anomaly_db` has no company), so it requires deployment authorization. Returns a header `DataTable` + `PagingInfo`. |
| `GetApiAnomalySummary` | Encrypted | Authenticated | API-anomaly counts grouped by `anomaly_kind` over an optional time window (monitoring summary). Returns an aggregate `DataTable` (`anomaly_kind` / `event_count`), unpaged. |
| `GetDbAnomalySummary` | Encrypted | Authenticated | DB-anomaly counts grouped by `anomaly_kind` over an optional time window. Cross-company infrastructure summary; requires deployment authorization. Returns an aggregate `DataTable` (`anomaly_kind` / `event_count`), unpaged. |
| `GetTopApiMethods` | Encrypted | Authenticated | Busiest API methods by anomaly count over an optional time window (monitoring hot-spots). Returns an aggregate `DataTable` (`method` / `event_count` / `max_elapsed_ms`), top-N. |
| `GetCrossCompanyLoginLog` | Encrypted | Authenticated | Filtered, paged list of `st_log_login` event headers of **every** company (time / company / user / event; company `*` selects the deployment operators' own entries). Requires deployment authorization (`ReadCrossCompanyLog`), which only an operator session has. Returns a header `DataTable` + `PagingInfo`. |
| `GetCrossCompanyApiAnomalyLog` | Encrypted | Authenticated | Filtered, paged list of `st_log_anomaly_api` headers of **every** company (time / company / user / anomaly-kind). Requires deployment authorization (`ReadCrossCompanyLog`). Returns a header `DataTable` + `PagingInfo`. |
| `GetAuditCompanies` | Encrypted | Authenticated | The id and name of every company, enabled or not, to filter the two lists above by. Requires deployment authorization (`ReadCrossCompanyLog`). |

## Audit side-effects

When the corresponding `AuditLogOptions` category is enabled (opt-in, off by default), these methods write an audit-trail row best-effort — the log write never changes the method result. See [Framework-Reserved Names §1.3](../reference/framework-reserved-names.md).

| Method | Log table | Recorded |
|--------|-----------|----------|
| `System.Login` / `System.Logout` | `st_log_login` | Login success / failure / lockout / logout |
| `System.OperatorLogin`, `System.OperatorExternalLogin`, `System.LinkOperatorIdentity` | `st_log_login` | Operator sign-in success / failure / lockout, with `*` as the company |
| `System.CreateSession` | `st_log_login` | `ServiceSessionCreated` for an issued session; `LoginFailed`, with source `System.CreateSession` and the reason, for a local call refused because it carries an access token, or because the account is not listed, does not exist or may not work in the company. A refusal names the requested account; `token_fingerprint` identifies the token the caller used |
| `Form.Save` | `st_log_change` | Data change (DataSet DiffGram before/after) |
| `Form.Delete` | `st_log_change` | Delete with the deleted record's before-image |
| `System.ChangePassword` | `st_log_change`, `st_log_login` | The change, with the login id and never the password, always recorded and marked sensitive; `LoginFailed` or `LockedOut` for a wrong current password |
| `System.ChangeOperatorPassword` | `st_log_change`, `st_log_login` | The change, with the operator id and never the password, recorded as a deployment operation (next row); `LoginFailed` or `LockedOut` for a wrong current password |
| Deployment operations of `System`: `CreateApiKey`, `SetApiKeyEnabled`, `SetApiKeyExpiry`, `AddCompany`, `RenameCompany`, `SetCompanyEnabled`, `AddTenant`, `RenameTenant`, `SetTenantHeadCompany`, `SetCompanyTenant`, `AddOperator`, `DisableOperator`, `ResetOperatorPassword`, `LinkOperatorIdentity`, `UnlinkOperatorIdentity`, `UnlinkOperatorIdentities`, `SaveIdentityProvider`, `SetIdentityProviderEnabled`, `SaveCustomizePluginSettings` | `st_log_change` | The operation and the values it set, never a password, an API key's secret or a client secret, marked sensitive. Recorded whenever `AuditLogOptions.Enabled` is on, even with `ChangeEnabled` off |
| `User.ResetUserPassword` | `st_log_change` | The reset, with the login id and never the password, always recorded and marked sensitive. A save of the `User` form is recorded the same way |
| `User.SetCompanyAccess`, `User.SetGroupAccountEnabled` | `st_log_change` | One entry for each company an account was let into or shut out of, and one for an access turned on or off, with the login id. Always recorded and marked sensitive |
| `Form.GetData` | `st_log_access` | Record view (who viewed which record) |
| *any API call* | `st_log_anomaly_api` | API Error / Timeout / Slow |

## See also

- [API Contract & BO Parameter Design](api-bo-contract-design.md) — Layered design rationale for Contract / Args / Result
- [Permission & Authorization](../security/permission-authorization.md) — what each `[ApiAccessControl]` requirement means at run time
- [ADR-004](../../../maintainers/adr/adr-004-messagepack-payload.md) and [ADR-044](../../../maintainers/adr/adr-044-payload-codec-negotiation.md) — the payload pipeline and per-request codec negotiation
