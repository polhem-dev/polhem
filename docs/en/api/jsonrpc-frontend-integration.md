# JSON-RPC Frontend Integration Guide

[繁體中文](../../zh-TW/api/jsonrpc-frontend-integration.md) · [← Docs Index](../README.md)

How to call the Polhem JSON-RPC backend from a JavaScript / TypeScript frontend
(React, Vue, Angular, Svelte, or vanilla) **without any .NET on the client**.

The ready-made client is [`polhem-connector-js`](https://github.com/polhem-dev/polhem-connector-js),
a TypeScript package; this guide explains the wire it speaks, for anyone who needs to know *why*
it works or has to write a client of their own.

---

## When to use this vs the .NET client

| Frontend stack | Client to use | Wire format |
|----------------|---------------|-------------|
| Blazor Server | `Polhem.Api.Client` (Local, or Remote) | Local: direct DI dispatch, no HTTP; Remote: as for Avalonia |
| Blazor WASM | `Polhem.Api.Client` (Remote) | `Encoded` MessagePack over HTTP, not encrypted: the browser runtime has no RSA, so methods that require `Encrypted` are refused |
| Avalonia (`Polhem.UI.Avalonia`: desktop, browser, iOS, Android) | `Polhem.UI.ApiBridge` over `Polhem.Api.Client` (Remote, or Local on desktop) | MessagePack + AES-CBC-HMAC over HTTP; the browser head sends `Encoded` payloads, as Blazor WASM does |
| .NET MAUI / WPF / WinForms | `Polhem.Api.Client` (Remote) | Same as above |
| **React / Vue / Angular / vanilla JS** | **fetch + JSON-RPC** (this guide) | **Plain JSON over HTTPS** |
| TypeScript SPA / Node.js client | Same — fetch + JSON-RPC, with optional TS types | Plain JSON over HTTPS |

If the frontend can host a .NET runtime, use `Polhem.Api.Client` — it gives you typed
contracts, MessagePack throughput, and payload encryption "for free". If the
frontend is JS, this guide is the path.

Payload encryption is **not** a .NET-only capability. The body codec is negotiated per request: a JS
client that wants `Encoded` or `Encrypted` declares `"codec": "json"` on the payload envelope and the
server answers with the same codec, while a request that declares no codec is read as MessagePack —
that is what [ADR-044](../../../maintainers/adr/adr-044-payload-codec-negotiation.md) exists for. The cross-language
artefacts for that path are [`wire-contracts/`](../../../wire-contracts/README.md) (a TypeScript contract
generated from the message types, the authoritative description of every request and response shape)
and [`wire-fixtures/`](../../../wire-fixtures/README.md) (golden body samples to check an implementation
against). [`polhem-connector-js`](https://github.com/polhem-dev/polhem-connector-js) is a TypeScript
client built on them.

See [ADR-013: Frontend API connection strategy](../../../maintainers/adr/adr-013-frontend-api-connection-strategy.md)
for the broader policy.

---

## Wire format

The Polhem JSON-RPC endpoint accepts the standard
[JSON-RPC 2.0](https://www.jsonrpc.org/specification) envelope with a custom
`params` shape:

### Request

```http
POST /api HTTP/1.1
Host: your.backend
Content-Type: application/json
X-Api-Key: <api-key>
Authorization: Bearer <access-token>     // omit for anonymous calls

{
  "jsonrpc": "2.0",
  "method": "System.Login",
  "params": {
    "format": 0,
    "value": { "companyId": "c001", "userId": "demo", "password": "demo", "clientPublicKey": "" }
  },
  "id": "<uuid>"
}
```

- `method` — `<ProgId>.<Action>`, dispatched to the BO by reflection
- `params.format` — `0` (`PayloadFormat.Plain`) for the plain path this guide covers. It is **not** restricted to that: since [ADR-044](../../../maintainers/adr/adr-044-payload-codec-negotiation.md) a JS client can also use `Encoded` / `Encrypted` by declaring `"codec": "json"` on the envelope, which needs only JSON, gzip, AES-CBC-HMAC and RSA — all available in the browser. The HMAC of an `Encrypted` payload covers more than the ciphertext: it also covers the direction (`0x01` for the parameters of a call, `0x02` for its result) and the request's `method` in UTF-8, so an encrypted payload opens only as the call it was written for. The exact bytes are specified in Polhem.JsonRpc's [ADR-003](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/maintainers/adr/adr-003-bind-method-into-payload-hmac.md); a payload without the binding fails authentication and is answered `-32603`. A host that requires the wire frame (`RequireFrame` in `AddPolhemPayload`) also expects a frame inside every `Encoded` and `Encrypted` body; polhem-connector-js does not write one, so against such a host a browser client can make only Plain calls, and cannot call the [replay-protected](api-method-reference.md#replay-protection) methods at all
- `params.value` — your args object, with **camelCase or PascalCase property names**
  (server deserializes case-insensitive)
- `id` — any client-chosen identifier echoed back in the response

### Response — success

```json
{
  "jsonrpc": "2.0",
  "result": {
    "format": 0,
    "value": {
      "accessToken": "f32bcd07-be16-44b9-be4a-db2bc669a6c2",
      "expiredAt": "2026-05-25T15:53:47.408399Z",
      "apiEncryptionKey": "",
      "userId": "demo",
      "userName": "Demo User",
      "timeZone": "Asia/Taipei",
      "culture": "en-US",
      "company": { "companyId": "c001", "companyName": "Demo Company" }
    },
    "type": ""
  },
  "id": "<echoed>"
}
```

The example is abridged: `company` has more members, and the value also carries `capabilities`,
`programCapabilities`, `userRowId` and `employeeRowId`.

### Response — error

```json
{
  "jsonrpc": "2.0",
  "error": {
    "code": -32099,
    "message": "Invalid username or password."
  },
  "id": "<echoed>"
}
```

Mutually exclusive: a response carries **either** `result` **or** `error`, never both. A framework
message such as this one is translated before it leaves the server: into the session's culture, or,
for a call with no session such as a failed sign-in, into the language of its `Accept-Language` header,
or the deployment's default language when the header names none the server knows.

### Why JS does not need `params.type`

The .NET client's wire format always carries `params.type` (e.g.
`"Polhem.Api.Core.Messages.System.LoginRequest, Polhem.Api.Core"`) because Encoded /
Encrypted bodies are opaque bytes. Even there the server does not take the type from the
caller: it decodes the body into the parameter type of the method the request addresses, and
refuses the call when `type` names a different type. `type` is a consistency check, not a
choice. Plain format does not need it at all:

- The target type is the parameter type of the addressed BO method, resolved by reflection
- The server reads `params.value` into that type directly; a Plain request is never decoded
  through `type`
- Polymorphic fields (e.g. `GetListArgs.Filter` → `FilterNode` subclasses)
  use their own `JsonConverter` with an inline `kind` discriminator, not the outer `type`

You may send `params.type` if you want (it's ignored on Plain); leaving it out
keeps payloads smaller. Regression coverage:
[`DispatchTests.Ping_PlainWith*`](../../../tests/Polhem.Api.Server.UnitTests/Dispatch/DispatchTests.cs)
asserts omitted, empty, and bogus `type` values all succeed.

### Values in a Plain body

A member typed `object` on the server — a filter condition's `value` and `secondValue`, a
`parameters` entry — names no CLR type in a Plain body, so the server binds it by JSON kind: a
string stays a string, an integer that fits becomes a `long` and any other number a `decimal`, a
boolean a `bool`, and an array an `object[]` (the shape the `In` operator expects). **A date or a
`Guid` is sent as a string and stays a string**: the server does not guess types from text.

A filter on a form's list or count is the exception. Its string values are converted to the type of
the field they are compared with before the query is built, so a date, a `Guid` or a quoted number
filters a typed column on every database (`GetListFilterValueDbTests` runs this on each one):

- a `DateTime` field reads ISO 8601 text as a UTC instant: text with an offset is moved to UTC by it,
  and text without one is taken to be UTC, so send UTC (`date.toISOString()` does);
- a `Date` field reads the date written, with no time-zone conversion. Send `yyyy-MM-dd`; do not
  send `date.toISOString()`, which turns local midnight east of UTC into the previous day;
- a `Guid`, numeric or `Boolean` field reads its invariant text form (`true` or `false`, a number
  with no group separators);
- a `Time` field reads `HH:mm` or `H:mm` and compares the fixed-width `HH:mm` the save stores, so
  `"8:30"` finds `"08:30"`; an empty string matches the rows not filled in, except on Oracle, which stores
  an empty string as `NULL`;
- `String` and `Text` fields keep the string, and so do the `Like`, `Contains`,
  `StartsWith` and `EndsWith` operators, since they match text.

A relation field converts by the `DbType` it declares, so declare the type of the column it reads.
A string that is not valid for its field's type is refused with `-32602 InvalidParams` and a message naming the
field, including text a database used to convert on its own, such as `""` for a number or `1` for a boolean. `parameters` entries and other `object`
members are not converted. A client that needs typed values there uses the JSON body codec
(`"codec": "json"` with `Encoded` or `Encrypted`), whose `[code, value]` envelope carries the type —
that envelope is what `WireValueEnvelope` in `wire-contracts/messages.d.ts` describes; a Plain body
carries the bare value instead.

Cells of a `DataTable` read by their column's `type`:

- **`Decimal` and `Int64` cells are JSON strings**, so no precision is lost to JavaScript's
  double-only numbers.
- **`Date`** is a calendar day: render it without a time of day and do not shift it through the
  browser time zone.
- **`DateTime`** is an instant and is always UTC in a response: convert it for display. A value
  sent back for saving needs no conversion, since the server does not use it; a filter value must be
  converted back to UTC before it is sent.

See [Temporal Types](../database/temporal-types.md) and [Time Zones](../database/datetime-timezone.md).

---

## Headers

| Header | Required | Value | Notes |
|--------|----------|-------|-------|
| `Content-Type` | Yes | `application/json` | JSON-RPC envelope |
| `X-Api-Key` | Yes, except for `System.Ping` | The application's API key | Until the deployment issues its first enabled key (`st_api_key`), any non-empty value passes; after that, only an issued, enabled, unexpired key does. See [API Key Management](../security/api-key-management.md). |
| `Authorization` | For methods declared `Authenticated` | `Bearer <accessToken>` | The GUID from `System.Login`'s response. A request without the header is an anonymous call, which only methods declared `Anonymous` accept. |
| `Accept-Language` | No | A language tag, such as `en-US` | The language of the error messages of a call without a session, such as a failed `System.Login`. The first tag is used; one the server does not know, or none, leaves the deployment's default language. A signed-in call uses the account's culture instead. A browser sends its own languages; set the header to the language your sign-in screen shows. |

A rejected API key, or an `Authorization` header that is not a well-formed `Bearer <guid>`, is refused
before the method runs, with **HTTP 200** and a JSON-RPC error `-32600` in the body. A missing, unknown or
expired token on a method that needs one reaches the method's access check and answers `-32001`, also with
HTTP 200. Check the body's `error`, not the HTTP status: by default only a body that is not `application/json`
(415) or is too large (413) gets another status, and a message of notifications only gets 204. A host can
answer errors with another status by setting `JsonRpcHttpOptions.StatusCodeSelector`; Polhem does not set it.

CORS must be configured on the host. The Northwind server opens a development-only policy
in [`Program.cs`](../../../apps/Polhem.Northwind/Polhem.Northwind.Server/Program.cs);
production hosts must restrict origins explicitly.

---

## Authentication flow

```
1. POST System.Login        →  { accessToken, expiredAt, userId, userName, timeZone, culture, company, ... }
2. POST <Method> (with token)
   ...
3. POST System.Logout       →  {}
```

Pass `clientPublicKey: ""` to `System.Login` to skip RSA key exchange (JS Plain
path does not need an encryption key). The server returns the AccessToken
unencrypted in `result.value.accessToken`.

The token is a `Guid` string. Tokens expire at the `expiredAt` the login response carries; after
that the backend answers authenticated calls with `-32001` (`Unauthorized`) and the client must sign
in again.

`System.Login` takes the company with the account and the password (`companyId`, `userId`, `password`), and
the session it creates belongs to that company: `SessionInfo.CompanyId` routes form CRUD to the company's
database and confines it to the company's rows, since several companies can share one database. A session
works in one company; to work in another, sign in again. The Northwind demo's company is `northwind`
(company ids are stored in lowercase, and `Login` accepts any case). An application form takes a progId of its own:
the framework reserves names such as `Employee` for its own forms (`st_employee`, see
[Framework-Reserved Names](../reference/framework-reserved-names.md)).

---

## Available methods

The complete catalog (with `[ApiAccessControl]` per method) lives at
[`docs/en/api/api-method-reference.md`](api-method-reference.md). Two of its columns decide what a
browser can call:

- **Protection.** A Plain call reaches only methods whose protection is `Public`. `Encoded` methods
  need an Encoded or Encrypted body, and `Encrypted` methods (the audit-log queries, the management
  of API keys, companies and tenants, and `System.ChangeOperatorPassword`) need an Encrypted one — the JSON
  codec path described above. `LocalOnly` methods (such as `System.CreateSession` and `System.SaveDefine`) refuse every remote call, whatever the
  format.
- **Auth.** `Anonymous` methods need no token; `Authenticated` ones do.

The `Public` methods, which a Plain client can call:

| Category | Methods |
|----------|---------|
| Anonymous | `System.Ping`, `System.GetCommonConfiguration`, `System.Login`, `System.OperatorLogin`, `<ProgId>.ExecFuncAnonymous` |
| Authenticated — Session | `System.Logout`, `System.GetDepartmentTree` |
| Authenticated — Definition | `System.GetDefine`, `System.GetFormSchema`, `System.GetFormLayout`, `System.GetLanguage`, `System.GetCustomizeFormLayout`, `System.GetCustomizeLanguage` |
| Authenticated — Form | `<ProgId>.GetList`, `GetLookup`, `GetNewData`, `GetData`, `Save`, `Delete`, `FieldValueChange`, `GetUserQueries`, `SaveUserQuery`, `DeleteUserQuery`, `SetDefaultUserQuery`, `ExecFunc` |

**Definitions arrive as XML**

Every definition method returns the definition as stored, serialized as XML, in `result.value.xml`
— the same XML `System.GetDefine` returns for that type. Definitions travel as XML on every path
because their nested collections are get-only on the .NET side: XmlSerializer fills the existing
instance, while JSON and MessagePack bind by writability and would drop those collections.

| Method | Args | Returns |
|--------|------|---------|
| `System.GetFormSchema` | `{ progId }` | `{ xml }` — the `FormSchema`: tables, fields, db types, relations |
| `System.GetFormLayout` | `{ progId, layoutId? }` | `{ xml }` — the base-layer `FormLayout`: sections, fields, controlType, row/column spans; an empty string when none is stored |
| `System.GetLanguage` | `{ lang, namespace }` | `{ xml }` — the `LanguageResource` for one namespace × one language (`Items` + `Enums`); an empty string when none is stored |
| `System.GetDefine` | `{ defineType, keys }` | `{ xml }` — any definition type a remote caller may read: `FormSchema`, `FormLayout`, `Language`, `MenuSettings`, `CurrencySettings`, `UnitSettings`. Other types are refused. |

Parse the XML with the browser's `DOMParser`; `parseDefineXml` in the TypeScript wrapper below turns it into
plain objects. Nothing is localized or merged on the server: the captions in a schema are the base text,
and the tenant's customization layer is a separate call (`System.GetCustomizeFormLayout`, `System.GetCustomizeLanguage`). To show captions in the user's
language, fetch `System.GetLanguage` with the user's culture and the form's `progId` as the
namespace, and apply its `Items` by the keys `FormSchemaLocalizer` uses (`Schema.DisplayName`,
`Table.<TableName>.DisplayName`, `Field.<FieldName>.Caption`).

A layout is authored at design time, never generated from the `FormSchema`, so JS can request
either independently. For schema-driven UI rendering, both are usually fetched together
(`GetFormSchema` for validation rules and captions, `GetFormLayout` for the UI shape). A layout
file describes structure only, so its captions are taken from the schema; an empty result means no
definition is stored, which is a configuration error rather than a cue to build one.

Method names are **case-sensitive** — `system.ping` will not dispatch.

---

## Error handling

`response.error.code` maps to [`JsonRpcErrorCode`](../../../src/Polhem.Api.Core/JsonRpc/JsonRpcErrorCode.cs).
Every JSON-RPC error comes with HTTP 200, a rejected API key included. The endpoint answers with
another status only for a request it does not read: 415 for a body that is not JSON, 413 for one
larger than it accepts. Up to 1.1.0 a response also echoed the method name in a `method` member;
1.2.0 dropped it.

| Code | Name | Meaning | Typical action |
|------|------|---------|----------------|
| `-32700` | `ParseError` | Malformed JSON in the request body | Fix client serialization |
| `-32600` | `InvalidRequest` | Not a valid JSON-RPC request (no `method`, wrong `jsonrpc`), a rejected API key, or a malformed `Authorization` header | Inspect headers and body |
| `-32601` | `MethodNotFound` | The method name is not `progId.action`, or names no action the business object exposes; the message is fixed and does not repeat the name | Check method name / casing |
| `-32602` | `InvalidParams` | The parameters carry no value to bind (no `params`, no `value`, or a `null` one); a `Plain` body could not be read into the type the method takes; or, while the host requires the wire frame, a signed-in session called a [replay-protected](api-method-reference.md#replay-protection) method with a `Plain` or `Encoded` payload; the message of these is always "Invalid params.". A filter value that cannot be read as the type of its field, or a value in a saved record that cannot be read as the type its field declares, answers this code too, with a message naming the field. Other arguments that are readable but invalid answer `-32099` | Fix the `params` shape or the named value, or call that method `Encrypted` |
| `-32603` | `InternalError` | Unhandled server-side exception (`-32000` up to 1.1.0). An `Encrypted` payload that fails authentication lands here too, so a client whose payload version does not match the server's sees it on every `Encrypted` call | Not user-facing. The message is "Internal server error" unless the server runs in debug mode. When every `Encrypted` call fails this way and other formats work, check that the client and the server are on matching versions |
| `-32001` | `Unauthorized` | The method needs a signed-in caller and the access token is missing, unknown or expired | Sign in again |
| `-32002` | `CompanyNotEntered` | Method needs company context and the session has none | Sign in again with `System.Login` |
| `-32003` | `CompanyAccessDenied` | Application code refused access to a company by throwing `CompanyAccessDeniedException`. The framework does not raise it: a sign-in to a company that does not exist or that the account may not enter answers `-32099` with "Invalid username or password." | Display denial; to work in another company, sign in to it with `System.Login` |
| `-32004` | `PermissionDenied` | Authenticated but no rights for this model/action | Display denial |
| `-32005` | `ReplayRejected` | The wire frame is missing, unreadable, repeats a sequence number, or its timestamp is outside the accepted window | Retrying the same frame will not help; check the client clock |
| `-32099` | `UserMessage` | A business-rule violation (validation, domain rule) with a message written for the end user; also a refused call such as a Plain call to an `Encrypted` method or a remote call to a `LocalOnly` one, which carries a fixed generic message ("Access denied.", "The request is not valid.") while the real reason is logged on the server | Display `message` to user |

For every code except `-32603`, `message` is written for the caller and safe to surface to the
end user. For `-32603`, never display the message — log internally and show a generic "request
failed" instead.

---

## TypeScript wrapper

A minimal TypeScript wrapper for projects that do not use `polhem-connector-js`. Standalone, no framework — bring your own state management. The message shapes
come from [`wire-contracts/messages.d.ts`](../../../wire-contracts/messages.d.ts), the generated contract,
rather than from copies written here: copy or sync that file into your project as `messages.d.ts`.

```typescript
// polhem-api-client.ts
import type {
  DeleteResponse, GetDataResponse, GetFormLayoutResponse, GetFormSchemaResponse,
  GetLanguageResponse, GetListResponse, GetNewDataResponse, LoginResponse,
  PagingOptions, SaveResponse, DataSet,
} from './messages';

const ENDPOINT = '/api';
const API_KEY = 'your-api-key';

let _accessToken: string | null = null;

export const setAccessToken = (t: string | null) => { _accessToken = t; };
export const getAccessToken = () => _accessToken;

export class RpcError extends Error {
  constructor(public code: number, message: string, public data?: unknown) {
    super(message);
    this.name = 'RpcError';
  }
}

interface JsonRpcResponse<T> {
  jsonrpc: '2.0';
  result?: { format: number; value: T; type: string };
  error?: { code: number; message: string; data?: unknown };
  id: string;
}

async function rpcCall<T>(method: string, value: object): Promise<T> {
  const body = {
    jsonrpc: '2.0',
    method,
    params: { format: 0, value },
    id: crypto.randomUUID(),
  };
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    'X-Api-Key': API_KEY,
  };
  if (_accessToken) headers.Authorization = `Bearer ${_accessToken}`;

  const res = await fetch(ENDPOINT, { method: 'POST', headers, body: JSON.stringify(body) });
  // By default every JSON-RPC error, a rejected API key included, comes with HTTP 200 and the
  // error in the body; only a body that is not JSON (415) or is too large (413) gets a 4xx.
  // Read the body first.
  const data = (await res.json().catch(() => undefined)) as JsonRpcResponse<T> | undefined;
  if (data?.error) throw new RpcError(data.error.code, data.error.message, data.error.data);
  if (!res.ok || !data?.result) throw new RpcError(res.status, `HTTP ${res.status} ${res.statusText}`);
  return data.result.value;
}

// ---- Definitions: stored XML parsed into plain objects ----

export type DefineValue = string | number | boolean | DefineNode | DefineNode[];
export interface DefineNode { [name: string]: DefineValue | undefined }

// Attributes become camelCase properties, and a wrapper element (Sections, Fields, Tables,
// Items ...) becomes an array. XmlSerializer leaves out attributes that hold their default
// value, so treat every property as optional.
export function parseDefineXml(xml: string | undefined): DefineNode | null {
  if (!xml) return null;
  const doc = new DOMParser().parseFromString(xml, 'application/xml');
  const failure = doc.querySelector('parsererror');
  if (failure) throw new Error(`Definition XML is malformed: ${failure.textContent}`);
  return elementToObject(doc.documentElement);
}

const camelCase = (name: string) => name.charAt(0).toLowerCase() + name.slice(1);

function elementToObject(el: Element): DefineNode {
  const obj: DefineNode = {};
  for (const attr of Array.from(el.attributes)) {
    if (attr.name.startsWith('xmlns')) continue;
    obj[camelCase(attr.name)] = coerce(attr.value);
  }
  for (const child of Array.from(el.children)) {
    const items = Array.from(child.children);
    const isWrapper = child.attributes.length === 0 && items.length > 0
      && items.every(item => item.tagName !== child.tagName);
    const key = camelCase(child.tagName);
    const value = isWrapper ? items.map(elementToObject) : elementToObject(child);
    const existing = obj[key];
    // Repeated elements without a wrapper (a LanguageEnum's entries) collect into an array.
    if (existing === undefined) obj[key] = value;
    else if (Array.isArray(existing) && !isWrapper) existing.push(value as DefineNode);
    else obj[key] = [existing as DefineNode, value as DefineNode];
  }
  return obj;
}

function coerce(value: string): string | number | boolean {
  if (value === 'true') return true;
  if (value === 'false') return false;
  if (/^-?\d+$/.test(value)) return Number(value);
  return value;
}

// Stubs for the common path; extend them as you consume more of the definition.
// The members of ControlType are those of Polhem.Definition.Layouts.ControlType.
export type ControlType =
  | 'Auto' | 'TextEdit' | 'ButtonEdit' | 'DateEdit' | 'YearMonthEdit' | 'DropDownEdit'
  | 'MemoEdit' | 'CheckEdit' | 'NumericEdit' | 'TimeEdit' | 'DateTimeEdit';

export interface LayoutField {
  fieldName: string;
  caption?: string;
  controlType?: ControlType;   // absent means the default, TextEdit
  rowSpan?: number;
  columnSpan?: number;
  visible?: boolean;
}

export interface LayoutSection {
  name: string;
  caption?: string;
  showCaption?: boolean;
  fields?: LayoutField[];
}

export interface LayoutGrid {
  tableName: string;
  caption?: string;
  allowActions?: string;
  columns?: Array<{ fieldName: string; caption?: string; controlType?: ControlType; visible?: boolean }>;
}

export interface FormLayout {
  layoutId: string;
  progId: string;
  caption?: string;
  columnCount?: number;
  sections?: LayoutSection[];
  details?: LayoutGrid[];
}

export interface FormSchema {
  progId: string;
  displayName?: string;
  categoryId?: string;
  listFields?: string;
  tables?: Array<{ tableName: string; displayName?: string; fields?: DefineNode[] }>;
}

export interface LanguageResource {
  namespace: string;
  lang: string;
  items?: Array<{ key: string; value: string }>;
  enums?: DefineNode[];
}

// ---- API surface ----

export const systemApi = {
  ping: () => rpcCall<unknown>('System.Ping', { clientName: 'app', traceId: crypto.randomUUID() }),
  login: (companyId: string, userId: string, password: string) =>
    rpcCall<LoginResponse>('System.Login', { companyId, userId, password, clientPublicKey: '' }),
  logout: () => rpcCall<unknown>('System.Logout', {}),
  getFormSchema: async (progId: string) =>
    parseDefineXml((await rpcCall<GetFormSchemaResponse>('System.GetFormSchema', { progId })).xml) as FormSchema | null,
  getFormLayout: async (progId: string, layoutId = '') =>
    parseDefineXml((await rpcCall<GetFormLayoutResponse>('System.GetFormLayout', { progId, layoutId })).xml) as FormLayout | null,
  getLanguage: async (lang: string, namespace: string) =>
    parseDefineXml((await rpcCall<GetLanguageResponse>('System.GetLanguage', { lang, namespace })).xml) as LanguageResource | null,
};

export const formApi = (progId: string) => ({
  getList: (selectFields = 'sys_id,sys_name,sys_rowid', paging: PagingOptions | null = null) =>
    rpcCall<GetListResponse>(`${progId}.GetList`,
      { selectFields, filter: null, sortFields: null, paging }),
  getNewData: () =>
    rpcCall<GetNewDataResponse>(`${progId}.GetNewData`, {}),
  getData: (rowId: string) =>
    rpcCall<GetDataResponse>(`${progId}.GetData`, { rowId }),
  save: (dataSet: DataSet) =>
    rpcCall<SaveResponse>(`${progId}.Save`, { dataSet }),
  delete: (rowId: string) =>
    rpcCall<DeleteResponse>(`${progId}.Delete`, { rowId }),
});
```

Without `paging`, `GetList` returns the first page of `PagingOptions.MaxPageSize` rows, and the
response's `paging.hasMore` says whether rows were left out. The request and response shapes of
every other method are in `wire-contracts/messages.d.ts`; regenerate rather than hand-edit them
(the file's [README](../../../wire-contracts/README.md) says how). Two differences from that file apply
to a Plain body: an `object`-typed member such as a filter value is a bare JSON value rather than a
`WireValueEnvelope` (see [Values in a Plain body](#values-in-a-plain-body)), and definitions are the
`xml` strings described above.

---

## See also

- [`polhem-connector-js`](https://github.com/polhem-dev/polhem-connector-js) — the TypeScript client built on this wire
- [`docs/en/api/api-method-reference.md`](api-method-reference.md) — full method catalog with `[ApiAccessControl]` per method
- [`wire-contracts/README.md`](../../../wire-contracts/README.md) — the generated TypeScript contract and how it is kept in step with the server
- [`maintainers/adr/adr-013-frontend-api-connection-strategy.md`](../../../maintainers/adr/adr-013-frontend-api-connection-strategy.md) — broader frontend connection policy
- [ADR-044](../../../maintainers/adr/adr-044-payload-codec-negotiation.md) — per-request codec negotiation
- [`src/Polhem.Api.Server/README.md`](../../../src/Polhem.Api.Server/README.md) — server-side dispatch internals
- [`src/Polhem.Api.Core/README.md`](../../../src/Polhem.Api.Core/README.md) — the wire layer both ends share
- [`src/Polhem.Api.Client/README.md`](../../../src/Polhem.Api.Client/README.md) — the .NET client this guide is the JS counterpart to
