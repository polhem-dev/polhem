# Polhem.Api.Contracts

> 前端、API 層與商業邏輯層共用的契約介面庫：Request/Response 介面與表單連接器合約。

[English](README.md)

## 架構定位

- **層級**：共用契約層。名稱雖有 API，但不屬於 API 層：`Polhem.Business` 與 `Polhem.Api.Core` 都相依於它，所以它位於兩者之下
- **三個基礎組件之一**（`Polhem.Core`、`Polhem.Definition`、`Polhem.Api.Contracts`），前端與後端都參考它們。這裡不得放只屬於某一側的東西：不放資料庫、MessagePack、JSON-RPC 或 ASP.NET，也不放 UI 框架、本機檔案儲存或使用者狀態。所有前端共用的 `Polhem.UI.Core` 只透過本套件接觸後端。見 [ADR-054](../../maintainers/adr/adr-054-front-end-decoupled-from-api-client.md)。
- **在相依圖中的位置**：見[專案相依性全景圖](../../docs/zh-TW/architecture/dependency-map.md)。**此處不逐一列出** —— 權威來源是 csproj，而散落在每份套件 README 的散文拷貝會漂且無人察覺。它們確實漂了：`Polhem.Hosting` 抽出後，有四份 README 的下游數個月都沒把它補上。

## 目標框架

- `net10.0` -- 存取現代執行階段 API 與效能改進

## 主要功能

### 驗證契約

- `ILoginRequest` / `ILoginResponse` -- 以 RSA 金鑰交換登入一家公司（用戶端傳送公司、帳號與 `ClientPublicKey`；伺服器回傳 `ApiEncryptionKey`、公司與能力快照）
- `ICreateSessionRequest` / `ICreateSessionResponse` -- 在某家公司為指定使用者 id 建立 Session，只接受行程內（本機）呼叫
- `ILogoutRequest` / `ILogoutResponse` -- 結束呼叫端的 Session

### 密碼、維運人員、公司與租戶

- `IChangePasswordRequest` / `IChangePasswordResponse` -- 使用者變更自己的密碼
- `IOperatorLoginRequest`、`IAddOperatorRequest`、`IDisableOperatorRequest`、`IResetOperatorPasswordRequest`、`IChangeOperatorPasswordRequest`（及其回應）-- 部署維運人員的登入與帳號
- `IListCompaniesRequest`、`IAddCompanyRequest`、`ISetCompanyEnabledRequest` 與其他 `*Company*` 配對 -- 部署中的公司
- `IListTenantsRequest`、`IAddTenantRequest`、`ISetTenantHeadCompanyRequest` 與其他 `*Tenant*` 配對 -- 租戶與各租戶的總公司

### 健康檢查

- `IPingRequest` / `IPingResponse` -- 輕量級 API 健康/連線檢查

### 定義 CRUD

- `IGetDefineRequest` / `IGetDefineResponse` -- 擷取 FormSchema 驅動的定義資料
- `ISaveDefineRequest` / `ISaveDefineResponse` -- 儲存定義資料變更

### 自訂函式執行

- `IExecFuncRequest` / `IExecFuncResponse` -- 呼叫伺服器端自訂函式（AnyCode 模式）

### 組態

- `IGetCommonConfigurationRequest` / `IGetCommonConfigurationResponse` -- 擷取共用應用程式組態

### 定義與組織

- `IGetFormSchemaRequest`、`IGetFormLayoutRequest`、`IGetLanguageRequest`（及其回應）-- 具型別的定義讀取
- `IGetCustomizePluginSettingsRequest` / `ISaveCustomizePluginSettingsRequest`（及其回應）-- 租戶的外掛設定
- `IGetDepartmentTreeRequest` / `IGetDepartmentTreeResponse` -- 公司的部門樹

### API 金鑰

- `ICreateApiKeyRequest`、`IListApiKeysRequest`、`ISetApiKeyEnabledRequest`、`ISetApiKeyExpiryRequest`（及其回應）-- API 金鑰管理

### 表單與稽核紀錄

- `Form/` -- `IGetListRequest`、`IGetDataRequest`、`IGetNewDataRequest`、`ISaveRequest`、`IDeleteRequest`、`IGetLookupRequest` 及其回應
- `Form/IFormApiConnector` -- 用戶端對單一程式呼叫的表單操作（`GetListAsync`、`GetLookupAsync`、`GetNewDataAsync`、`GetDataAsync`、`SaveAsync`、`DeleteAsync`），回傳上述的回應介面。前端相依於這個合約而非傳輸：`Polhem.Api.Client` 的 `FormApiConnector` 以 JSON-RPC 實作它，沒有 Polhem 後端的應用程式則以自己的資料實作它。
- `Form/IFormApiConnectorFactory` -- `Create(progId)` 回傳某個程式的 `IFormApiConnector`；前端的畫面解析它來建立連接器。
- `Form/IFieldValueChangeConnector`、`IFieldValueChangeRequest`、`IFieldValueChangeResponse` -- 標示 `ValueChangeCallback` 的欄位變動時回呼表單的 business object，並傳回它要求在該列修改的內容。實作它的連接器才能讓前端發出這個呼叫；JSON-RPC 的 `FormApiConnector` 有實作。
- `Form/IUserQueryConnector` -- 使用者在表單上儲存的查詢；`Form/IUserPasswordConnector` -- 為公司帳號設定新密碼；`Form/IGroupAccessConnector` -- 帳號可進入集團中的哪些公司。三者各有自己的請求 / 回應配對，前端會檢查連接器是否實作它。
- `AuditLog/` -- 異動、存取、登入與異常紀錄查詢，以及 `IAuditLogListResponse`、`IAuditLogAggregateResponse`、`RecordFieldChange`

## 主要公開 API

| 介面 / 類別 | 用途 |
|-------------|------|
| `ILoginRequest` / `ILoginResponse` | RSA 金鑰交換登入契約 |
| `ICreateSessionRequest` / `ICreateSessionResponse` | Session 建立契約 |
| `IPingRequest` / `IPingResponse` | 健康檢查契約 |
| `IGetDefineRequest` / `IGetDefineResponse` | 定義擷取契約 |
| `ISaveDefineRequest` / `ISaveDefineResponse` | 定義儲存契約 |
| `IExecFuncRequest` / `IExecFuncResponse` | 自訂函式執行契約 |
| `IGetCommonConfigurationRequest` / `IGetCommonConfigurationResponse` | 組態擷取契約 |
| `IFormApiConnector` / `IFormApiConnectorFactory` | 前端所相依的表單連接器契約 |

## 設計慣例

- **軸分命名空間** -- 介面依 `System` / `Form` / `AuditLog` 子命名空間分組，對映 `Polhem.Business.*` 與 `Polhem.Api.Core.Messages.*` 兩層，使「合約介面、訊息實作、商業物件」三者共用同一軸。跨 BO 的泛用 `IExecFunc*` 派發契約保留在根命名空間 `Polhem.Api.Contracts`（鏡像 `Polhem.Api.Core.Messages` 根層的 `ExecFunc*` 實作）。
- **純介面定義** -- 每個 API 操作以 `IXxxRequest` / `IXxxResponse` 配對定義，表單連接器則以 `IFormApiConnector` 定義；本專案不含任何實作邏輯。
- **不帶序列化標註** -- 資料類別如 `RecordFieldChange` 是帶 public 可讀寫屬性的普通型別。它們與 wire 的綁定以手寫 formatter 的形式住在 `Polhem.Api.Core`，因此本套件不相依任何傳輸格式（[ADR-036](../../maintainers/adr/adr-036-wire-serialization-externalized.md)）。
- **RSA 安全機制** -- 登入契約包含 `ClientPublicKey`（用戶端產生）與 `ApiEncryptionKey`（伺服器產生），用於安全金鑰交換。
- **啟用可為 Null 參考型別**（`<Nullable>enable</Nullable>`）。

## 這些介面為什麼存在

它們不是裝飾性的標記——有兩個機制在執行期與編譯期依賴它們。

**1. 讓一個靜默的反射複製保證完整。** 每一次 API 呼叫都經內部的 `ApiInputConverter.Convert` 雙向轉換，
而它是**以屬性名稱比對**來複製的：入站由伺服端的參數繫結器呼叫，把 wire 訊息轉成 BO 參數；
出站由 `ApiOutputConverter` 呼叫，把 BO 結果轉成 wire 回應。名稱對不上就靜默跳過——不擲例外、
不警告，呼叫看起來成功但該欄位是空的。正因為 `LoginRequest` 與 `LoginArgs` 都實作
`ILoginRequest`，編譯器才會逼兩邊帶同一組成員，複製也就不可能只複製一半。

**2. 作為 wire 不變式的判別依據。** `DateTimeWireGuard` 以回應契約
（`IGetListResponse`、`ISaveResponse`、`IAuditLogListResponse` 等）做 pattern matching，
辨識出帶有 `DataSet` 或裸 `DateTime` 的 payload，並對其強制 ADR-032 的 wire 不變式。

配對的兩側都由測試把關，而非靠人工 review：`ApiContractPairingTests`（位於
`Polhem.Api.Core.UnitTests`）確認每個 `ApiRequest` / `ApiResponse` 子型別都實作對應契約；
`BusinessContractPairingTests`（位於 `Polhem.Business.UnitTests`）對每個 `BusinessArgs` /
`BusinessResult` 做同樣的事。兩道閘門都是因為該側曾經漏過而且沒人發現才補上的。

> 這裡沒有「契約 → 實作」的執行期註冊表。曾經有一個（`ApiContractRegistry`），
> 為的是「BO 回傳純 POCO」這個從未發生的情境；它已被移除，該做的轉換
> `ApiOutputConverter` 本來就在做。

## 目錄結構

介面依軸分子資料夾（資料夾＝子命名空間）；跨 BO 的 `IExecFunc*` 配對保留在根層。

```
Polhem.Api.Contracts/
  IExecFuncRequest.cs / IExecFuncResponse.cs          # 根層 — 跨 BO 泛用派發
  System/                                             # namespace Polhem.Api.Contracts.System
  Form/                                               # namespace Polhem.Api.Contracts.Form
  AuditLog/                                           # namespace Polhem.Api.Contracts.AuditLog
```
