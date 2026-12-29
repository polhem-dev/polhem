<!-- source: en/api/api-call-flow.md blob: 763d5720ef79ccf9036eee1faa0da5bc339bc480 -->
# 一次 API 呼叫的處理流程

[English](../../en/api/api-call-flow.md) · [← 文件索引](../README.md)

Polhem 框架怎麼處理一次 API 呼叫：從用戶端的 connector 方法，到伺服器上的 business object 方法，再回到用戶端。Polhem 的 API
建立在 Polhem.JsonRpc 套件之上：傳輸、dispatcher、filter 管線與 payload 外殼都屬於它們，寫在 Polhem.JsonRpc 的
[一次呼叫的處理流程](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/request-flow.zh-TW.md)。本文只寫 Polhem
在上面加了什麼：呼叫者是誰、session 金鑰怎麼交換並進到外殼、business object 方法之前跑哪些檢查，以及 MessagePack 本體怎麼選。
串流呼叫見 [api-streamed-calls.md](api-streamed-calls.md)。

設定值與預設值寫在持有它們的型別上；各步驟背後的理由記在各節連結的 ADR（英文）。

## 總覽

```mermaid
sequenceDiagram
    participant App as 應用程式
    participant Con as ApiConnector<br/>(System / Form / AuditLog)
    participant Pr as Provider<br/>(Remote 或 Local)
    participant D as JsonRpcDispatcher
    participant BO as Business object

    App->>Con: 例如 FormApiConnector.ExecuteAsync(action, value)
    Con->>Pr: ProgId.Action，value 封進 payload 外殼
    Pr->>D: HTTP POST，或同一程序內呼叫
    D->>D: 呼叫者是誰、能不能呼叫這個方法
    D->>BO: Action(args)
    BO-->>D: 結果
    D-->>Pr: JSON-RPC response，結果以同一格式封裝
    Pr-->>Con: 回應
    Con-->>App: 具型別的回應，或例外
```

- **每次呼叫都帶 payload 外殼。** 在 Polhem.JsonRpc 裡 payload 套件是選用的；Polhem 的用戶端一律經過 `PayloadConnector`，
  伺服器一律執行 `PolhemPayloadFilter`。`Plain` 呼叫一樣有外殼，只是值是一般 JSON。
- **兩種 provider，同一條路徑。** remote provider 透過 `HttpTransport` 送到 host 以 `MapJsonRpc` 對映的端點。local provider
  （`PolhemApiClient.CreateLocal`）透過 `InProcessTransport` 直接進入同一程序的 dispatcher，所以下面的 HTTP 檢查不會執行，
  其餘都相同。
- **一次 HTTP 呼叫只有一個請求。** `PolhemJsonRpc.CreateServerOptions` 建出的伺服器選項拒絕 batch，理由寫在該方法上。

## 登入：session 金鑰

`Encrypted` 呼叫需要一把兩端都有、其他人都沒有的金鑰。Polhem 在登入時為每個 session 發一把，以 RSA 交給用戶端。

```mermaid
sequenceDiagram
    participant SC as SystemApiConnector
    participant BO as SystemBusinessObject
    participant KP as IApiEncryptionKeyProvider
    participant S as Session 儲存

    SC->>SC: 產生 RSA 金鑰對
    SC->>BO: System.Login（Encoded）<br/>公司代號、帳號、密碼、用戶端公鑰
    BO->>BO: 檢查鎖定、驗證帳密
    BO->>KP: GenerateKeyForLogin(新的 access token)
    KP-->>BO: Session 金鑰
    BO->>S: 寫入 session seed，快取含金鑰的 SessionInfo
    BO->>BO: 以用戶端公鑰加密金鑰
    BO-->>SC: Access token、加密後的金鑰、時區
    SC->>SC: 以私鑰解出金鑰<br/>Session.SignIn(token, key, zone)
```

- **登入之前**，`SystemApiConnector.InitializeAsync` 以 `Plain` 呼叫讀取伺服器設定，採用其中的壓縮器與加密器。外殼不會寫出
  這兩者，所以兩端必須一致；這份未經驗證的回答裡哪些部分用戶端不採用，寫在 `InitializeAsync` 上。
- **登入本身是 `Encoded`**，因為這時還沒有金鑰。金鑰以用戶端的公鑰加密後傳回。
- **金鑰提供者由部署決定**，由 `BackendComponents.ApiEncryptionKeyProvider` 指名。框架內附的提供者與預設是哪一個，列在
  [Polhem.Business README](../../../src/Polhem.Business/README.zh-TW.md#驗證與安全)。只把金鑰存在 session 裡的提供者，無法從
  seed 重建 session；見 [`IApiEncryptionKeyProvider`](../../../src/Polhem.Definition/Security/IApiEncryptionKeyProvider.cs)
  的 `SupportsSessionRebuild`。
- **瀏覽器用戶端沒有 session 金鑰。** .NET 在 browser-wasm 上無法產生 RSA 金鑰，所以用戶端不送公鑰、也拿不到金鑰。它的
  `Encrypted` 呼叫會改以 `Encoded` 送出，要求 `Encrypted` 的方法會拒絕。
- **加密不能取代 TLS。** 用戶端的公鑰與設定的回答都沒有經過驗證，在純 HTTP 上，中間人可以替換其中任何一個
  （[ADR-014](../../../maintainers/adr/adr-014-jsonrpc-plain-public-default.md)）。

## 每次呼叫：金鑰進到外殼

登入之後，同一個用戶端的每個 connector 都用同一份憑證呼叫。在伺服器上，Polhem.JsonRpc 的 payload filter 透過
`IPayloadServerPolicy` 提出的問題，由 Polhem 回答。

```mermaid
sequenceDiagram
    participant Con as ApiConnector
    participant PC as PayloadConnector
    participant PF as PayloadFilter<br/>(在 PolhemPayloadFilter 內)
    participant Pol as PolhemPayloadPolicy
    participant KP as IApiEncryptionKeyProvider

    Con->>PC: 格式、codec、session 金鑰、下一個序號
    PC->>PF: 以 session 金鑰封裝的請求
    PF->>Pol: GetKeyAsync
    Pol->>KP: GetKey(這次呼叫的 access token)
    KP-->>PF: Session 金鑰
    PF->>Pol: 重放範圍、是否要求唯一序號、payload 型別
    Pol-->>PF: Access token、ApiAccessControl 的 ReplayProtection、ActionPayloadType
    PF->>PF: 打開請求（Polhem.JsonRpc）
```

- **用戶端每次呼叫只讀一次憑證**，所以送出的 token 與封裝用的金鑰一定屬於同一次登入，即使另一個執行緒同時重新登入也一樣。
- **格式可能在用戶端被調低。** 非 debug 模式的 local 用戶端一律送 `Plain`；沒有 session 金鑰時，`Encrypted` 呼叫改以
  `Encoded` 送出。規則寫在 `ApiConnector` 上。收到的格式夠不夠，由伺服器決定，見下一節。
- **序號來自 session**，同一個 session 的所有 connector 共用。伺服器只在方法宣告 `ReplayProtection = UniqueSequence`、
  host 要求 wire frame、而且是已登入的遠端呼叫時才檢查：見[重放防護](api-method-reference.md#重放防護)與
  [ADR-042](../../../maintainers/adr/adr-042-api-replay-protection.md)。
- **參數型別由方法決定**，不採用呼叫者寫在外殼上的型別名稱。理由寫在 `ActionPayloadType` 上。

外殼怎麼封裝與打開（gzip、frame、AES-CBC 以及綁定方向與 method 的 HMAC）屬於 Polhem.JsonRpc：見
[payload 外殼](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/request-flow.zh-TW.md#payload-外殼)。

## 伺服器：呼叫者是誰、能呼叫什麼

Polhem 掛在 dispatcher 的 object factory、method policy、兩個 filter、parameter binder 與 exception mapper 上，依下列順序執行：

```mermaid
sequenceDiagram
    participant D as JsonRpcDispatcher
    participant OF as PolhemObjectFactory
    participant AF as PolhemAccessFilter
    participant PF as PolhemPayloadFilter
    participant B as PolhemParameterBinder
    participant BO as Business object

    D->>OF: CreateObject(ProgId)
    OF->>OF: 僅限 HTTP：檢查 X-Api-Key 與 Authorization
    OF-->>D: 這個 access token 的 business object
    D->>D: 找 action（PolhemMethodPolicy）
    D->>AF: 執行 filter
    AF->>AF: ApiAccessValidator：存取需求、保護等級對照格式
    AF->>PF: next
    PF->>PF: 打開外殼
    PF->>B: 綁定參數
    B->>BO: Action(args)
    BO-->>PF: 結果
    PF->>PF: ApiOutputConverter，再封裝結果
    PF-->>AF: 完成
    AF->>AF: 記錄慢速呼叫
```

- **呼叫者是誰。** 經 HTTP 的呼叫在 business object 建立之前就先檢查：`X-Api-Key` header 由 `IApiKeyValidator` 檢查
  （[API 金鑰管理](../security/api-key-management.md)），接著整個請求由 `IApiAuthorizationValidator` 檢查，它也從
  `Authorization` header 讀出 access token。沒有這個 header 的請求是匿名呼叫。同一程序內的呼叫由 transport 帶入 access
  token，這裡不檢查。
- **哪些方法存在。** `PolhemMethodPolicy` 只公開接受一個參數、而且受
  [`ApiAccessControlAttribute`](../../../src/Polhem.Definition/Attributes/ApiAccessControlAttribute.cs) 涵蓋（標在方法、
  它覆寫的方法或類別上）的方法。其他方法一律當作不存在回答。analyzer 規則 POLHEM3001 會在建置時報出沒有涵蓋的公開方法
  （[Analyzer 規則](../reference/analyzer-rules.md)）。
- **這個呼叫者能不能呼叫。** `PolhemAccessFilter` 只讀外殼的 `format`，拿它對照 attribute：`Authenticated` 方法需要有效的
  access token，格式也必須達到方法的 [`ApiProtectionLevel`](../../../src/Polhem.Definition/Security/ApiProtectionLevel.cs)。
  `LocalOnly` 方法拒絕所有遠端呼叫。local 呼叫只略過保護等級：`Authenticated` 方法在行程內同樣需要有效的 token。框架各方法的設定見
  [API 方法參考](api-method-reference.md)。
- **存取 filter 先執行**，所以被拒絕的呼叫不會花任何解密與反序列化的成本。自行組伺服器選項的 host 必須保持這個順序；透過
  `AddJsonRpcServer` 加入的 filter 排在框架的之後。
- **參數與結果會轉換。** binder 把打開的值讀成 wire 請求型別，再轉成 business 層的參數；`ApiOutputConverter` 在封裝之前把結果
  轉成 wire 回應型別。三層的分工見 [API ↔ BO 契約設計](api-bo-contract-design.md)。
- **錯誤。** `PolhemExceptionMapper` 透過錯誤契約，把例外轉成用戶端收到的錯誤；用戶端讀同一份契約重建例外
  （[ADR-043](../../../maintainers/adr/adr-043-error-contract-single-registry.md)）。已登入的使用者能碰到哪些角色與資料，
  在 business object 內決定：見[權限與授權](../security/permission-authorization.md)。

## MessagePack 本體

`Encoded` 或 `Encrypted` 的本體由 codec 序列化，每個請求在外殼裡寫明自己的 codec，伺服器以請求用的 codec 回答。

```mermaid
flowchart LR
    F{"format"} -->|Plain| J["值為一般 JSON<br/>不用 codec"]
    F -->|Encoded / Encrypted| C{"外殼裡的 codec"}
    C -->|沒有寫| M["messagepack"]
    C -->|messagepack| M
    C -->|json| JS["json"]
```

- **.NET 用戶端**用 MessagePack，除非 `ApiConnector.PayloadCodec` 指名其他 codec，每個 connector 各自設定。框架的 formatter
  與 wire 契約是為 MessagePack 寫的（[ADR-004](../../../maintainers/adr/adr-004-messagepack-payload.md)、
  [ADR-030](../../../maintainers/adr/adr-030-messagepack-name-based-keys.md)、
  [ADR-037](../../../maintainers/adr/adr-037-wire-explicit-registration.md)）。
- **其他語言的用戶端**指名 `json`，不需要 MessagePack：[JSON-RPC 前端整合](jsonrpc-frontend-integration.md)。
- **沒有寫 codec 的請求以 MessagePack 讀取**，因為在 codec 協商之前的用戶端都不寫
  （[ADR-044](../../../maintainers/adr/adr-044-payload-codec-negotiation.md)）。
- **codec 只改變序列化那一步。** 壓縮、加密與 frame 對每種 codec 都一樣。兩端使用的選項由 `PolhemPayload` 組出，哪些不能改
  寫在它的 remarks。

## 延伸閱讀

- [一次串流呼叫的處理流程](api-streamed-calls.md)
- [端到端開發手冊](../guides/development-cookbook.md#請求處理管線)：以一張圖畫出整條請求管線
- Polhem.JsonRpc：[一次呼叫的處理流程](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/request-flow.zh-TW.md)
  與 [security.zh-TW.md](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/security.zh-TW.md)
