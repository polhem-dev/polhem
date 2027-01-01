<!-- source: en/api/api-method-reference.md blob: 9474844adcc4455d721101d3f94fc864b4246ea7 -->
# API 方法參考

[English](../../en/api/api-method-reference.md) · [← 文件索引](../README.md)

本文件為**單頁總覽**：列出所有透過 JSON-RPC 對外公開的 BO 方法，
依 BO 軸分組。每列標註該方法的 wire-level [合約介面](api-bo-contract-design.md)、
BO 層 Args / Result 型別、`[ApiAccessControl]` 設定，與一行用途說明。

> **真相來源。** 本參考由 `BoApiSurfaceTests`（位於
> `tests/Polhem.Business.UnitTests/`）與 BO 源碼對照：它逐列比對下方表格的方法、
> Protection 與 Auth，以及重放防護清單，與 `Polhem.Business` 裡的 `[ApiAccessControl]`
> 宣告是否一致。新增或修改方法時必須同步更新本文件與測試 baseline，否則該測試會失敗。
> 用途欄與敘述文字不在檢查範圍內。

> 想知道框架保留哪些 `progId`？見 [框架保留命名](../reference/framework-reserved-names.md)。

## 欄位說明

| 欄位 | 意義 |
|------|------|
| **Method** | JSON-RPC `method` 欄位 — `progId.action`。對應 `SystemActions` / `FormActions` / `AuditLogActions` 常數。 |
| **Protection** | `[ApiAccessControl]` 第一參數。可用值與各自語意見 `ApiProtectionLevel` 的 XML doc（[`src/Polhem.Definition/Security/ApiProtectionLevel.cs`](../../../src/Polhem.Definition/Security/ApiProtectionLevel.cs)）。注意下表除了傳輸層級外也用到 `LocalOnly`。 |
| **Auth** | `[ApiAccessControl]` 第二參數，見 [`src/Polhem.Definition/Security/ApiAccessRequirement.cs`](../../../src/Polhem.Definition/Security/ApiAccessRequirement.cs)。 |
| **用途** | 一行摘要；完整說明見對應 BO 方法的 XML doc。 |

### 重放防護

下列方法另外宣告了 `ReplayProtection = UniqueSequence`：每次呼叫都必須帶一個該 session 沒用過的
序號，否則伺服端回 `-32005 ReplayRejected`。host 開啟 wire frame（`AddPolhemPayload` 的 `RequireFrame`，
預設關閉）後才會檢查。此時已登入 session 的遠端呼叫只接受 Encrypted：Plain 或 Encoded 呼叫會被拒絕，
回 `-32602 InvalidParams`，所以用戶端 session 必須有加密金鑰，用戶端也必須寫入 wire frame。
polhem-connector-js 不寫 frame，所以開關開啟時，以它建構的瀏覽器用戶端無法呼叫這些方法。行程內呼叫不受檢查。
其他格式為何無法防護，見 `ApiReplayProtection` 的 XML doc。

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

### 命名慣例（Contract / Args / Result 可由 action 推導）

下方表列的每一個 `<Action>`，對應的合約 / BO 型別都依固定 pattern 推導：

- **Wire 合約**：`Polhem.Api.Contracts.<Axis>.I<Action>Request` / `I<Action>Response`
- **Wire DTO**：`Polhem.Api.Core.Messages.<Axis>.<Action>Request` / `<Action>Response`
- **BO Args / Result**：`Polhem.Business.<Axis>.<Action>Args` / `<Action>Result`

`<Axis>` 為 `System`、`Form` 或 `AuditLog`。Base 軸的 `ExecFunc` 相關型別位於各命名空間的根
（`Polhem.Api.Contracts.IExecFuncRequest`、`Polhem.Api.Core.Messages.ExecFuncRequest`、
`Polhem.Business.ExecFuncArgs`）。

例如 `GetLanguage` → `IGetLanguageRequest` / `IGetLanguageResponse` /
`GetLanguageArgs` / `GetLanguageResult`，皆屬 `System` 軸。IDE「跳至符號」即可從 action 名
直達任一型別，無需在表格內重複列出。

**請求側依此 pattern，但有下列例外；回應側則不依此 pattern。** 這些例外沿用其延伸對象的型別：
`ExecFuncAnonymous` 用 `ExecFuncArgs` / `ExecFuncRequest`，`GetCustomizeFormLayout` 用
`GetFormLayoutArgs`，`GetCustomizeLanguage` 用 `GetLanguageArgs`（結果型別亦同）。
多個 action 回應形狀相同時共用同一個回應型別，不各自宣告一份一模一樣的。AuditLog 軸全軸如此：
清單查詢（`GetChangeLog`、`GetLoginLog`、`GetAccessLog`、`GetApiAnomalyLog`、`GetDbAnomalyLog`、
`GetCrossCompanyLoginLog`、`GetCrossCompanyApiAnomalyLog`）回
`AuditLogListResponse` / `AuditLogListResult`，聚合查詢（`GetApiAnomalySummary`、`GetDbAnomalySummary`、
`GetTopApiMethods`）回 `AuditLogAggregateResponse` / `AuditLogAggregateResult`，只有 `GetChangeDetail`
的回應型別與 action 同名。不確定時，請看 BO 方法簽章。

## 軸：Base（`BusinessObject`）

定義於基底類別，所有 BO 軸繼承使用。

| Method | Protection | Auth | 用途 |
|--------|------------|------|------|
| `ExecFunc` | Public | Authenticated | 通用 dispatch 機制，依名稱呼叫 host 定義的自訂方法。 |
| `ExecFuncAnonymous` | Public | Anonymous | 同 `ExecFunc` 但開放未登入呼叫（如註冊流程）。 |

## 軸：System（`SystemBusinessObject`）

單例系統層級 BO，wire 上以 `System.<action>` 派發。

| Method | Protection | Auth | 用途 |
|--------|------------|------|------|
| `Ping` | Public | Anonymous | Liveness 探針;回傳 server timestamp。 |
| `GetCommonConfiguration` | Public | Anonymous | 以 XML 回傳伺服端的 `CommonConfiguration`（payload options、debug flag、預設語系等）。 |
| `Login` | Public | Anonymous | 讓帳號登入一家公司，並把 session 綁定到該公司；回傳 access token、以 RSA 加密的 session 加密金鑰、使用者的時區與語系、公司，以及[權限與授權](../security/permission-authorization.md)第 6 節的 capability 快照。帳號必須屬於該公司，或持有該公司的已啟用授權；公司不存在或已停用時，回應的錯誤與密碼錯誤相同。要在另一家公司工作，請重新登入。 |
| `CreateSession` | LocalOnly | Anonymous | 為指定 user id 在某家公司發行 session，**不驗憑證** —— 這正是它與 `Login` 的差異。屬受信任呼叫端操作：遠端呼叫與帶存取權杖的呼叫一律拒絕，主機沒有列在 `Polhem:ServiceSessions` 的帳號也會拒絕。 |
| `Logout` | Public | Authenticated | 銷毀目前 session。使用同一個資料庫的其他伺服器，在下一次 cache-notify 輪詢後就會拒絕它。 |
| `OperatorLogin` | Public | Anonymous | 部署維運人員以帳號與密碼登入，不帶公司；回傳 access token、以 RSA 加密的 session 加密金鑰，以及維運人員的名稱、時區與 culture。只讀取 `st_operator`：公司帳號無法在此登入，維運帳號也無法經 `Login` 登入。這個 session 具備部署層授權，沒有公司。 |
| `ChangeOperatorPassword` | Encrypted | Authenticated | 先檢查目前的密碼，再變更已登入維運人員自己的密碼，並結束該維運人員的其他 session，呼叫的這一個保持登入。目前密碼輸入錯誤另有自己的鎖定計數。不是維運人員的 session 一律拒絕。 |
| `ChangePassword` | Encoded | Authenticated | 先檢查目前的密碼，再變更已登入公司帳號自己的密碼，並結束該帳號的其他 session，呼叫的這一個保持登入。目前密碼輸入錯誤另有自己的鎖定計數。維運人員的 session 會被拒絕。API 用戶端有 session 金鑰時一律加密這個呼叫；WebAssembly 用戶端沒有金鑰，與登入一樣靠 HTTPS 保護。 |
| `AddOperator` | LocalOnly | Authenticated | 建立部署維運帳號；由主機的 `db operator add` 執行。用戶端需要維運人員的 session，且只能在行程內呼叫；遠端呼叫一律拒絕。 |
| `DisableOperator` | LocalOnly | Authenticated | 停用維運帳號並結束它的 session；由主機的 `db operator disable` 執行。用戶端需要維運人員的 session，且只能在行程內呼叫；遠端呼叫一律拒絕。 |
| `ResetOperatorPassword` | LocalOnly | Authenticated | 為維運帳號設定新密碼、啟用它、結束它的 session，並移除連結的外部身分；由主機的 `db operator reset` 執行。用戶端需要維運人員的 session，且只能在行程內呼叫；遠端呼叫一律拒絕。 |
| `ListSignInProviders` | Public | Anonymous | 回傳每個啟用中外部身分提供者的代號與名稱（登入頁在任何人登入前就要顯示），以及開始登入的網址。宿主沒有註冊外部登入時兩者皆為空（[維運人員的外部登入](../security/permission-authorization.md#維運人員的外部登入)）。 |
| `OperatorExternalLogin` | Public | Anonymous | 兌換外部登入的一次性代碼。身分已連結維運帳號時，回傳與 `OperatorLogin` 相同的 session；尚未連結時不給 session，改回傳一張票券，交給 `LinkOperatorIdentity`。其他結果一律回同一個錯誤，實際原因記在登入日誌。 |
| `LinkOperatorIdentity` | Public | Anonymous | 驗證維運帳號的代號與密碼後，把票券所代表的身分連結到該帳號，並登入。密碼錯誤會計入 `OperatorLogin` 的鎖定次數，票券在到期前仍可使用。 |
| `ListOperatorIdentities` | Encrypted | Authenticated | 列出已登入維運人員所連結的外部身分。 |
| `UnlinkOperatorIdentity` | Encrypted | Authenticated | 驗證目前密碼後，移除已登入維運人員的一個外部身分，並結束該維運人員的其他 session；發出呼叫的 session 維持登入。 |
| `GetOperatorIdentities` | LocalOnly | Authenticated | 列出某個維運帳號的外部身分；由主機的 `db operator identities` 執行。用戶端需要維運人員的 session，且只能在行程內呼叫；遠端呼叫一律拒絕。 |
| `UnlinkOperatorIdentities` | LocalOnly | Authenticated | 移除某個維運帳號的所有外部身分並結束它的 session；由主機的 `db operator unlink` 執行。用戶端需要維運人員的 session，且只能在行程內呼叫；遠端呼叫一律拒絕。 |
| `ListIdentityProviders` | Encrypted | Authenticated | 列出外部身分提供者，含已停用的。只回報是否已設定用戶端密鑰，絕不回傳內容。僅限部署維運人員的 session。 |
| `SaveIdentityProvider` | Encrypted | Authenticated | 新增或修改身分提供者。用戶端密鑰加密後儲存；留空表示沿用已儲存的密鑰，但變更位址時除外。已有身分連結時變更位址或用戶端代號，須由呼叫者確認後才會儲存。不會啟用或停用既有的提供者。僅限部署維運人員的 session。 |
| `SetIdentityProviderEnabled` | Encrypted | Authenticated | 啟用或停用身分提供者。停用後無法再以它登入；既有的 session 繼續有效，連結也保留。僅限部署維運人員的 session。 |
| `TestIdentityProvider` | Encrypted | Authenticated | 讀取提供者位址上的 discovery 文件，並比對其中的 issuer 與位址。不會送出用戶端代號或密鑰。僅限部署維運人員的 session。 |
| `GetDefine` | Public | Authenticated | 以 XML 原樣回傳任一定義型別（選單則套用 session 租戶的覆寫）。遠端呼叫者只能讀取 client 渲染表單與選單所需的型別 —— `FormSchema`、`FormLayout`、`Language`、`MenuSettings`、`CurrencySettings`、`UnitSettings`；其餘型別遠端一律拒絕。行程內，公司的 session 只能讀取同一組型別；維運人員的 session 可讀取任何型別。 |
| `SaveDefine` | LocalOnly | Authenticated | XML envelope 持久化定義資料；同時失效對應 cache slot。寫入定義屬部署期作業，遠端呼叫一律拒絕 —— 讀取請用 `GetDefine`。行程內需要維運人員的 session，公司的 session 會被拒絕。 |
| `GetCustomizePluginSettings` | LocalOnly | Authenticated | 以 XML 讀回單一租戶的業務 plugin 綁定；該租戶沒有客製時回空字串。LocalOnly 的理由同 `SaveCustomizePluginSettings`。行程內需要維運人員的 session，公司的 session 會被拒絕。 |
| `SaveCustomizePluginSettings` | LocalOnly | Authenticated | 儲存單一租戶的業務 plugin 綁定，整份取代。寫入前逐一驗證每個綁定型別——必須可載入、繼承 `FormBusinessPlugin`、且恰好 override 綁定宣告的那個時點——一筆不合格就整份拒存。這些綁定決定「哪些程式碼會在存檔與刪除流程裡執行」，因此遠端呼叫一律拒絕。行程內需要維運人員的 session，公司的 session 會被拒絕。 |
| `CreateApiKey` | Encrypted | Authenticated | 發放 API 金鑰，完整明文金鑰**只回傳一次** —— 伺服端只存雜湊，無法再次顯示。金鑰屬於整個部署、不屬於任何公司，因此呼叫者需要部署層授權（`IDeploymentAuthorizationService`），行程內呼叫也一樣；只有部署維運人員的 session（`OperatorLogin`）持有它，公司的帳號永遠不會持有，僅「已登入」也不足。第一個維運帳號由主機的 `db operator add` 建立。 |
| `ListApiKeys` | Encrypted | Authenticated | 列出已發放的金鑰（含已停用），回傳的摘要**不帶任何憑證素材** —— 儲存的雜湊絕不離開伺服端。把關同 `CreateApiKey`。 |
| `SetApiKeyEnabled` | Encrypted | Authenticated | 啟用或停用金鑰。停用即撤銷路徑，**立即**在所有伺服器行程生效，不等快取過期。把關同 `CreateApiKey`。 |
| `SetApiKeyExpiry` | Encrypted | Authenticated | 設定或清除金鑰的到期時間。與 `CreateApiKey` 不同，此處接受已過去的時間（退役既有金鑰的正當手段）。把關同 `CreateApiKey`。 |
| `ListCompanies` | Encrypted | Authenticated | 列出所有公司（含停用的），各自所屬的租戶與是否為該租戶的總公司，以及 `IsMultiTenant` 與新公司可用的資料庫。只有維運帳號的 session 可以呼叫，公司的帳號一律不行。 |
| `AddCompany` | Encrypted | Authenticated | 新增公司與它的第一位管理員，並給予 `Administrator` 角色。`IsMultiTenant` 時必須指定既有的租戶（`TenantId`）；否則歸入唯一的租戶。管理員寫入之前，公司會以停用狀態列出；寫入失敗時會移除公司，重做一次即可補完。伺服器在過程中停止時，公司會維持停用：請對它執行 `db seed-admin`，再啟用公司。密碼以雜湊儲存，不會出現在日誌或稽核紀錄。公司的幣別為 `USD`；要用其他幣別時，在主機上以 `db seed-admin --currency` 建立。把關同 `ListCompanies`。 |
| `RenameCompany` | Encrypted | Authenticated | 變更公司名稱。代碼與資料庫不能變更。把關同 `ListCompanies`。 |
| `SetCompanyEnabled` | Encrypted | Authenticated | 啟用或停用公司。停用後拒絕登入，並結束該公司的所有 session：本伺服器立即生效，其他伺服器在輪詢後生效。停用集團的總公司，也會結束它的帳號在其他公司的 session。把關同 `ListCompanies`。 |
| `ListTenants` | Encrypted | Authenticated | 列出租戶的名稱、總公司與公司數。把關同 `ListCompanies`。 |
| `AddTenant` | Encrypted | Authenticated | 新增沒有公司的租戶。代號之後不能變更，租戶也不能刪除。未設定 `IsMultiTenant` 時拒絕。把關同 `ListCompanies`。 |
| `RenameTenant` | Encrypted | Authenticated | 變更租戶名稱。把關同 `ListCompanies`。 |
| `SetTenantHeadCompany` | Encrypted | Authenticated | 指定租戶的總公司；代號為空字串時清除。公司必須屬於該租戶。目前或新的總公司已授權帳號進入其他公司時拒絕（停用的授權也算），無法讀取它們的資料庫時也拒絕。把關同 `ListCompanies`。 |
| `SetCompanyTenant` | Encrypted | Authenticated | 把公司移到另一個租戶。公司是所屬租戶的總公司，或有總公司的帳號獲准進入該公司時拒絕（停用的授權也算），無法讀取該總公司的資料庫時也拒絕。未設定 `IsMultiTenant` 時拒絕。把關同 `ListCompanies`。 |
| `GetFormSchema` | Public | Authenticated | 以 XML 原樣回傳單一 `FormSchema` —— 不做在地化，也不套客製覆寫。 |
| `GetFormLayout` | Public | Authenticated | 以 XML 原樣回傳 base 層的 `FormLayout`；未存檔時回空字串。 |
| `GetDepartmentTree` | Public | Authenticated | 以 typed 物件（JSON / MessagePack）回傳當前公司的部門樹（per-company 組織階層）；session 沒有公司時為 `null`。 |
| `GetLanguage` | Public | Authenticated | 以 XML 原樣回傳單一 `(Lang, Namespace)` 配對的 `LanguageResource`；未存檔時回空字串。 |
| `GetCustomizeFormLayout` | Public | Authenticated | 以 XML 回傳 session 租戶的 `FormLayout` 覆寫；該租戶沒有客製時回空字串。customize code 取自 session，絕不由呼叫端提供。 |
| `GetCustomizeLanguage` | Public | Authenticated | 以 XML 回傳 session 租戶的 `LanguageResource` 覆寫；該租戶沒有客製時回空字串。 |

> **定義以存檔原樣的 XML 傳輸。** `GetFormSchema`、`GetFormLayout`、`GetLanguage`
> 是逐型別的入口，回傳的 XML 與 `GetDefine` 對同一型別回傳的相同，在每種 payload 格式與
> codec 下都能用。在地化與客製層由呼叫端處理：`GetCustomize*` 方法回傳租戶層，
> `FormSchemaLocalizer` 與 `CustomizeOverlay`（都在 `Polhem.Definition`）負責套用，
> 伺服端與每種 client 都跑同一份程式碼。

## 軸：Form（`FormBusinessObject`）

per-program BO 實體，wire 上以 `<progId>.<action>` 派發（例如 `Employee.GetList`、`Order.Save`）。

| Method | Protection | Auth | 用途 |
|--------|------------|------|------|
| `GetList` | Public | Authenticated | Master table 列表查詢；支援 `Filter` / `Sort` / `Paging`。過濾與排序欄位必須是表單的表所宣告的欄位，受保護欄位一律拒絕。未帶 `Paging` 時回傳第一頁、筆數為 `PagingOptions.MaxPageSize`，結果的 `Paging.HasMore` 表示是否還有未回傳的列。套用呼叫者的 `Read` record scope。 |
| `GetLookup` | Public | Authenticated | Lookup 開窗候選列查詢；投影由 server 依 `FormSchema.LookupFields` 解析（未宣告 fallback `sys_id` / `sys_name`，一律附 `sys_rowid`）。`SearchText` 比對字串型 lookup 欄位；未帶分頁時套預設分頁。候選資料依第一個可排序的開窗欄位排列。刻意不受表單 `Read` 動作權限把關，但候選列限於呼叫者的 `Read` record scope（在表單權限模型上沒有 `Read` 授權的呼叫者看不到任何候選列）；BO 可覆寫 `LookupAppliesRecordScope` 退出此限制。 |
| `GetNewData` | Public | Authenticated | 回傳空白 `DataSet` 骨架（含 FormSchema 預設值 + server 派發的 `sys_rowid`）。 |
| `GetData` | Public | Authenticated | 依 `RowId` 載入單筆主檔列（與其所有子表列）。 |
| `Save` | Public | Authenticated | 將 `DataSet` 持久化，依每列 `RowState` dispatch INSERT / UPDATE / DELETE。 |
| `Delete` | Public | Authenticated | 依 `RowId` 直接刪除單筆主檔列。 |
| `FieldValueChange` | Public | Authenticated | 使用者變更標記 `FormField.ValueChangeCallback` 的欄位時呼叫；回傳要寫入同一列其他欄位的值（`Values`），以及要標在欄位上的訊息（`Errors`／`Warnings`）。需要表單權限模型的 `Create` 或 `Update` 權限。關聯欄位依對應，從被關聯表單取值，套用該表單開窗查詢的規則（`GetLookupFilter` 與 `Read` record scope）；其他需求由 BO 覆寫此方法。回傳的值不會再引發回呼。 |
| `GetUserQueries` | Public | Authenticated | 以 `DataTable` 列出呼叫者在此表單可套用的使用者查詢（自己的在前，其後是其他使用者共用的），並回傳呼叫者的預設查詢（`DefaultRowId`）。需要 `Read` 權限。 |
| `SaveUserQuery` | Public | Authenticated | 新增使用者查詢（`RowId` 為空）或覆寫既有的；只有建立者能覆寫、改名或設為共用。`Criteria` 文字由前端產生，原樣儲存。需要 `Read` 權限。 |
| `DeleteUserQuery` | Public | Authenticated | 刪除建立者自己的使用者查詢，並清除指向它的所有預設設定。需要 `Read` 權限。 |
| `SetDefaultUserQuery` | Public | Authenticated | 設定呼叫者自己在此表單的預設使用者查詢，可指向其他使用者共用的查詢；`RowId` 為空時清除。需要 `Read` 權限。 |

### 帳號維護（`UserBusinessObject`）

保留的 `User` 表單除了上述 action 之外還有下列幾個，以 `User.<Action>` 呼叫。這個表單拒絕 `Delete`：帳號只能停用，
不能刪除。

| 方法 | Protection | Auth | 用途 |
|------|------------|------|------|
| `ResetUserPassword` | Encoded | Authenticated | 為呼叫者的公司擁有的帳號設定新密碼，並結束該帳號在這家公司與所有可進入的公司的 session。需要 `User` 權限模型的 `Update` 權限，且帳號必須在呼叫者的 record scope 內。payload 的保護方式與 `System.ChangePassword` 相同。 |
| `GetCompanyAccess` | Encoded | Authenticated | 限總公司：列出集團內各公司的名稱，以及某個帳號能否進入，不含這些公司的其他資料。需要 `User` 權限模型的 `Update` 權限，且帳號必須由總公司擁有，並在呼叫者的 record scope 內。 |
| `SetCompanyAccess` | Encoded | Authenticated | 限總公司：讓這樣的帳號進入某些公司，或不再進入某些公司。取消時會移除它在那家公司的角色，並結束它在那裡的 session。已由那家公司停用的，不會因此重新啟用。登入代號在某家公司已有人使用時會拒絕。需要的權限與 `GetCompanyAccess` 相同。 |
| `GetGroupAccounts` | Encoded | Authenticated | 限集團的其他公司：列出可以進入呼叫者公司的總公司帳號，以及它們在這裡的角色。需要 `User` 權限模型的 `Read` 權限；record scope 受限的呼叫者得到空清單。 |
| `SetGroupAccountEnabled` | Encoded | Authenticated | 限集團的其他公司：停用或重新啟用這樣的帳號進入呼叫者的公司。停用會結束它在這裡的 session，角色保留。需要 `User` 權限模型的 `Update` 權限，且 record scope 不受限。 |

這四個進入公司的 action 只在公司集團中可用，不論各公司是否共用資料庫。不是集團時一律拒絕並說明原因，
已存的授權紀錄也不會讓任何人進入。

## 軸：Audit Log（`AuditLogBusinessObject`）

對 `st_log_*` 稽核表的唯讀查詢（稽核軌跡的**讀取**側；寫入側即下方副作用）。以 `AuditLog.<action>` 派發。以公司為範圍的 action 皆以 `AuditLog` 權限模型 gate（需 `Read` 授權），避免一般使用者讀他人軌跡，結果並限縮於呼叫者當前公司。`GetDbAnomalyLog`、`GetDbAnomalySummary`、`GetCrossCompanyLoginLog`、`GetCrossCompanyApiAnomalyLog` 與 `GetAuditCompanies` 不以公司為範圍，改為要求部署層授權（`IDeploymentAuthorizationService`），本機呼叫亦同；框架只授予維運人員的 session（`System.OperatorLogin`）這項授權。

change 軸採**清單 / 明細**二段式：`GetChangeLog` 只回輕量事件**標頭**（分頁 `DataTable`，不含 DiffGram）；DiffGram 由 `GetChangeDetail` 依單筆事件按需還原。

| 方法 | Protection | Auth | 用途 |
|------|------------|------|------|
| `GetChangeLog` | Encrypted | Authenticated | `st_log_change` 事件標頭清單，依 typed filter（時間範圍 / 使用者 / progId / rowKey / 異動類型）+ 分頁。典型用法：某表單某期間的異動（`ProgId` + 時間範圍）、某人某期間的異動（`UserId` + 時間範圍）、或單筆記錄歷程（`ProgId` + `RowKey`）。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetChangeDetail` | Encrypted | Authenticated | 以事件 `SysRowId` 取單筆，將其 `changes_xml` 由伺服器端還原：`Fields` 為結構化的欄位級新舊值；`DataSet` 為含主檔與明細表的異動內容——新增為 Added 列、修改為帶原值的 Modified 列、刪除為刪除前的原單。payload 尚未帶內嵌 schema 時記錄的事件，`DataSet` 為 `null`。 |
| `GetLoginLog` | Encrypted | Authenticated | `st_log_login` 事件標頭的過濾分頁清單（時間 / 使用者 / event）。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetAccessLog` | Encrypted | Authenticated | `st_log_access` 檢視記錄標頭的過濾分頁清單（時間 / 使用者 / progId / rowKey）。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetApiAnomalyLog` | Encrypted | Authenticated | `st_log_anomaly_api` 標頭的過濾分頁清單（時間 / 使用者 / method / anomaly-kind）。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetDbAnomalyLog` | Encrypted | Authenticated | `st_log_anomaly_db` 標頭的過濾分頁清單（時間 / databaseId / anomaly-kind）。屬跨公司的基礎設施檢視（`st_log_anomaly_db` 無公司維度），因此需要部署層授權。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetApiAnomalySummary` | Encrypted | Authenticated | 依 `anomaly_kind` 彙總 API 異常筆數（可帶時間窗，監控摘要）。回傳聚合 `DataTable`（`anomaly_kind` / `event_count`），無分頁。 |
| `GetDbAnomalySummary` | Encrypted | Authenticated | 依 `anomaly_kind` 彙總 DB 異常筆數（可帶時間窗）。跨公司基礎設施摘要；需要部署層授權。回傳聚合 `DataTable`（`anomaly_kind` / `event_count`），無分頁。 |
| `GetTopApiMethods` | Encrypted | Authenticated | 依異常筆數取最忙的 API 方法（可帶時間窗，監控熱點）。回傳聚合 `DataTable`（`method` / `event_count` / `max_elapsed_ms`），前 N 筆。 |
| `GetCrossCompanyLoginLog` | Encrypted | Authenticated | **所有**公司的 `st_log_login` 事件標頭，可篩選、分頁（時間 / 公司 / 使用者 / 事件；公司填 `*` 為部署維運者自己的紀錄）。需要部署層級授權（`ReadCrossCompanyLog`），只有維運者的 session 具備。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetCrossCompanyApiAnomalyLog` | Encrypted | Authenticated | **所有**公司的 `st_log_anomaly_api` 標頭，可篩選、分頁（時間 / 公司 / 使用者 / 異常種類）。需要部署層級授權（`ReadCrossCompanyLog`）。回傳標頭 `DataTable` + `PagingInfo`。 |
| `GetAuditCompanies` | Encrypted | Authenticated | 所有公司（含停用）的代號與名稱，供上面兩個清單篩選。需要部署層級授權（`ReadCrossCompanyLog`）。 |

## 稽核副作用

當對應的 `AuditLogOptions` 類別啟用時（opt-in，預設關閉），以下方法會 best-effort 寫一筆稽核記錄——寫 log 不影響方法結果。見 [框架保留命名 §1.3](../reference/framework-reserved-names.md)。

| 方法 | Log 表 | 記錄內容 |
|------|--------|---------|
| `System.Login` / `System.Logout` | `st_log_login` | 登入成功 / 失敗 / 鎖定 / 登出 |
| `System.OperatorLogin`、`System.OperatorExternalLogin`、`System.LinkOperatorIdentity` | `st_log_login` | 維運人員登入成功 / 失敗 / 鎖定，公司記為 `*` |
| `System.CreateSession` | `st_log_login` | 發行工作階段時記 `ServiceSessionCreated`；本機呼叫因帶存取權杖，或帳號未列入清單、不存在或不得在該公司作業而被拒絕時，記 `LoginFailed`，來源為 `System.CreateSession`，並附原因。拒絕紀錄中的帳號是被要求的帳號；呼叫端所用的權杖由 `token_fingerprint` 識別 |
| `Form.Save` | `st_log_change` | 資料異動（DataSet DiffGram 新舊值） |
| `Form.Delete` | `st_log_change` | 刪除，含被刪記錄的 before-image |
| `System.ChangePassword` | `st_log_change`、`st_log_login` | 變更本身，含登入代號、絕不含密碼，一律記錄並標為敏感；目前密碼錯誤時記 `LoginFailed` 或 `LockedOut` |
| `System.ChangeOperatorPassword` | `st_log_change`、`st_log_login` | 變更本身，含維運帳號代號、絕不含密碼，以部署層操作記錄（見下一列）；目前密碼錯誤時記 `LoginFailed` 或 `LockedOut` |
| `System` 的部署層操作：`CreateApiKey`、`SetApiKeyEnabled`、`SetApiKeyExpiry`、`AddCompany`、`RenameCompany`、`SetCompanyEnabled`、`AddTenant`、`RenameTenant`、`SetTenantHeadCompany`、`SetCompanyTenant`、`AddOperator`、`DisableOperator`、`ResetOperatorPassword`、`LinkOperatorIdentity`、`UnlinkOperatorIdentity`、`UnlinkOperatorIdentities`、`SaveIdentityProvider`、`SetIdentityProviderEnabled`、`SaveCustomizePluginSettings` | `st_log_change` | 操作本身與它設定的值，絕不含密碼、API 金鑰本身或用戶端密鑰，並標為敏感。只要 `AuditLogOptions.Enabled` 開啟就記錄，`ChangeEnabled` 關閉時亦同 |
| `User.ResetUserPassword` | `st_log_change` | 重設本身，含登入代號、絕不含密碼，一律記錄並標為敏感。`User` 表單的儲存以相同方式記錄 |
| `User.SetCompanyAccess`、`User.SetGroupAccountEnabled` | `st_log_change` | 帳號每多或少一家可進入的公司各記一筆，停用或重新啟用記一筆，含登入代號。一律記錄並標為敏感 |
| `Form.GetData` | `st_log_access` | 檢視記錄（誰看了哪筆） |
| *任何 API 呼叫* | `st_log_anomaly_api` | API 錯誤 / 逾時 / 過久 |

## 參考

- [API 合約 & BO 參數設計](api-bo-contract-design.md) — Contract / Args / Result 分層設計原理
- [權限與授權](../security/permission-authorization.md) —— 各個 `[ApiAccessControl]` 要求在執行期的實際語意
- [ADR-004](../../../maintainers/adr/adr-004-messagepack-payload.md) 與 [ADR-044](../../../maintainers/adr/adr-044-payload-codec-negotiation.md) —— payload 管線與逐請求 codec 協商
