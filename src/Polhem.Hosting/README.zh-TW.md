# Polhem.Hosting

> Polhem 框架的組合根（composition root）——將後端服務註冊到任意 `IServiceCollection`，不依賴 ASP.NET Core。

[English](README.md)

## 架構定位

- **層級**：組合根（DI 註冊）
- **在相依圖中的位置**：見[專案相依性全景圖](../../docs/zh-TW/architecture/dependency-map.md)。**此處不逐一列出** —— 權威來源是 csproj，而散落在每份套件 README 的散文拷貝會漂且無人察覺。它們確實漂了：`Polhem.Hosting` 抽出後，有四份 README 的下游數個月都沒把它補上。
- 也可由沒有 ASP.NET Core 的宿主使用：在行程內執行後端的桌面 head、主控台、Worker Service 與整合測試。

組合根本質上橫跨所有層，因此「API 層不得引用 Repository 層」這條約束不適用於此。適用的是：此套件**沒有
自己的 SQL**。它的 hosted service 都只是外殼 —— cache-notify 輪詢器透過 `ICacheNotifyReader`（`Polhem.Db`）
讀取，預設的稽核 sink 透過 `IAuditLogWriteRepository`（`Polhem.Repository.Abstractions`，實作在
`Polhem.Repository`）寫入。`db` 指令背後的資料庫初始化，透過 `IAdministratorSeedRepository` 寫入第一位管理員，
透過 `ICompanyRowAssignmentRepository` 把既有資料指派給公司。此套件若建構 `DbCommandSpec` 或 `DbBatchSpec`、
經由 `DbAccess` 執行語句（`Execute*`、`Query*`、`Update*`），或建立、執行 ADO.NET 命令，
`HostingHoldsNoSqlGateTests`（`tests/Polhem.Hosting.UnitTests`）會失敗。

## 目標框架

- `net10.0`

## 何時引用此套件

| 宿主類型 | 引用方式 |
|---------|---------|
| ASP.NET Core web host | `Polhem.Hosting`，HTTP 端點另加 `Polhem.JsonRpc.AspNetCore` |
| 在行程內執行後端的桌面 head、主控台、Worker Service | 直接引用 `Polhem.Hosting` |
| 整合測試 | 直接引用 `Polhem.Hosting` |

只與遠端伺服器溝通的 head（以遠端端點使用 `Polhem.Api.Client`）不需要此套件。在自己行程內執行後端的 head
兩者都要引用：以 `AddPolhemFramework` 建立後端，再把產生的 `IServiceProvider` 傳給 `PolhemApiClient.CreateLocal`。

## 主要公開 API

| 類別 / 成員 | 用途 |
|------------|------|
| `PolhemHostApplicationBuilderExtensions.AddPolhemBackend` | 在以 `IHostApplicationBuilder` 建立的宿主（Web 應用程式、Worker Service、generic host）中啟動後端：除非 `PolhemBackendOptions.DefinePath` 另行指定，否則從建置輸出往上尋找 `Define` 資料夾；補上該資料夾還沒有的框架預設定義；讀取 `SystemSettings.xml`（指定 common 資料庫時改讀存放在其中的設定）、初始化 `SysInfo`，再呼叫 `AddPolhemPayload` 與 `AddPolhemFramework`。回傳它註冊的 `PathOptions` |
| `PolhemFrameworkServiceCollectionExtensions.AddPolhemFramework` | 將框架服務（`IDefineAccess`、`IDbAccessFactory`、`IBusinessObjectFactory`、JSON-RPC dispatcher 與其選項、`IInProcessTransportFactory`（供 `PolhemApiClient.CreateLocal` 使用）、各 hosted service 等）註冊至傳入的 `IServiceCollection` |
| `PolhemFrameworkServiceCollectionExtensions.AddPolhemApiKeyGateCheck` | 尚未發行 API key 時於啟動時記錄 log。供以 HTTP 提供 API 的宿主使用 |
| `PolhemFrameworkServiceCollectionExtensions.AddPolhemPayload` | 依 `CommonConfiguration.ApiPayloadOptions` 註冊伺服器讀寫 payload 外殼所用的選項（壓縮器、加密器、frame）。不呼叫時採預設值：gzip、aes-cbc-hmac、不開 frame。.NET 用戶端把相同設定存放在 `PolhemApiClient.PayloadOptions` |
| `IAuditLogSink` | 稽核紀錄的去處。預設寫入 log 資料庫；在 `AddPolhemFramework` 之前註冊自己的實作即可送往別處 |
| `IDatabaseInitializer` | 建立 `DatabaseSettings` 的資料庫、建立或升級 `DbCategorySettings` 的資料表，並建立第一位管理員與公司。由 `AddPolhemFramework` 註冊 |
| `DatabaseCommandLine.TryRun` | 從主機的命令列執行 `db` 指令（建立資料庫、建立與升級資料表、建立第一位管理員…），背後是 `IDatabaseInitializer` |

## 使用方式

請先註冊資料庫提供者（見 `Polhem.Db` 的 README）。

### ASP.NET Core 宿主

```csharp
using Polhem.Hosting.DependencyInjection;
using Polhem.JsonRpc.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddPolhemBackend();
builder.Services.AddJsonRpcServer();
builder.Services.AddPolhemApiKeyGateCheck();

var app = builder.Build();
app.MapJsonRpc("/api");
app.Run();
```

`AddPolhemBackend` 以 callback 接受選項（`PolhemBackendOptions`）：`DefinePath`、`CustomizePath`、
`MaterializeDefaults` 與 `MaterializeOptions`、`MasterKeyProvider`、`CommonDatabase`、`HostSecurity`，以及 `ServiceSessionAccounts`。不建立 `IHostApplicationBuilder`
或以其他方式載入設定的宿主，自己依序呼叫 `SystemSettingsLoader.Load`、`SysInfo.Initialize`、`AddPolhemPayload` 與
`AddPolhemFramework`（主金鑰 provider 與 `CreateSession` 的帳號清單由它的 `PolhemFrameworkOptions` 傳入）。

### 主金鑰

主金鑰用來解密 `SystemSettings.xml` 中加密的金鑰；這個檔案本身不記錄主金鑰從哪裡來。宿主預設從環境變數
`POLHEM_MASTER_KEY` 讀取。`AddPolhemBackend` 也會讀取設定區段 `Polhem:MasterKeySource`，例如寫在
`appsettings.Development.json`：

```json
{
  "Polhem": {
    "MasterKeySource": { "Type": "File", "Value": "Master.key", "AutoCreate": true }
  }
}
```

`Type` 為 `Environment`（`Value` 是變數名稱）或 `File`（`Value` 是路徑，相對路徑以定義檔資料夾為基準）。
`AutoCreate` 會在主金鑰不存在時建立一把，只適合單一開發主機。要把主金鑰放在別處（例如 key vault），實作
`IMasterKeyProvider` 並設定 `PolhemBackendOptions.MasterKeyProvider`，它優先於設定區段。

**同一套部署的所有後端主機必須使用同一把主金鑰**：共用設定裡的加密金鑰與資料庫密碼都是用它加密的。

### 背景作業的工作階段

`CreateSession` 不需要密碼就能讓帳號登入某家公司，供主機的程式碼代表該帳號執行作業。它只接受在行程內、不帶存取權杖的呼叫，
而且帳號必須列在主機的清單中；清單預設是空的：

```json
{
  "Polhem": {
    "ServiceSessions": [ { "CompanyId": "c001", "UserId": "batch" } ]
  }
}
```

`UserId` 會與資料庫存放的登入帳號做完全相同的比對。`PolhemBackendOptions.ServiceSessionAccounts` 可在程式中設定清單，並優先於
設定區段；自行呼叫 `AddPolhemFramework` 的主機改設 `PolhemFrameworkOptions.ServiceSessionAccounts`。沒有有效公司代碼或使用者帳號的項目會讓
主機在啟動時停止。請為每個背景作業準備專屬帳號，只給作業需要的角色，不要列入個人帳號。

這個區段請只放在一個設定來源。.NET 會逐項合併多個來源的陣列，所以 `appsettings.Production.json` 的清單較短時，
`appsettings.json` 其餘的項目仍然有效，空的清單也不會移除任何項目。在程式中設定的清單會取代整個區段。

在自身行程內執行後端的前端（例如 Local 模式的 Blazor Server），尚未登入的訪客所用的 client 同樣能發出這個呼叫，因為 `CreateSession` 本身不要求登入，
所以不要在那裡的頁面提供 `CreateSession`。

### 多台主機共用設定

預設每台主機從自己的定義檔資料夾讀取 `SystemSettings.xml` 與 `DatabaseSettings.xml`，所以有多台後端主機的部署，
每台都要放一份。主機也可以改從 common 資料庫的 `st_define` 資料表讀取這兩份設定，同一套部署的所有主機就讀同一組資料列。
在主機的設定中指定 common 資料庫：

```json
{
  "Polhem": {
    "CommonDatabase": { "DatabaseType": "SQLServer", "ConnectionString": "Server=db;Database=common;..." },
    "Security": { "IsDebugMode": false, "AllowedTypeNamespaces": [ "Contoso.Models" ] }
  }
}
```

連線字串請以機密的方式提供（例如環境變數 `Polhem__CommonDatabase__ConnectionString`，或 key vault 的設定提供者）。
它會照原樣使用，不能用 `enc:` 加密：解密資料庫密碼的金鑰就存放在需要用這條連線才能讀到的設定裡。
`PolhemBackendOptions.CommonDatabase` 可在程式中設定同樣的內容，並優先於設定區段。呼叫 `AddPolhemBackend` 之前，
先註冊該資料庫的 provider 與 dialect。

這個模式下：

- 存放的 `DatabaseSettings` 只放公司與日誌資料庫。主機從自己的設定加入 `common` 項目；存放的設定裡若有 `common`
  項目，主機會停止啟動。
- `IsDebugMode` 與 `AllowedTypeNamespaces` 取自主機的 `Polhem:Security` 區段（或 `PolhemBackendOptions.HostSecurity`），
  避免一次修改就對所有主機開啟。存放的設定若有這兩個值，主機會停止啟動。不在這個模式時會拒絕這個區段：
  兩個值仍寫在 `SystemSettings.xml`。
- 其他定義也都存放在同一個資料庫，由 `DbDefineStorage` 讀寫；在 `BackendComponents.DefineStorage` 指定其他 storage，
  或在 `BackendComponents.DefineAccess` 指定 `CacheDefineAccess` 以外的實作，都會讓主機停止啟動。
- **`st_define` 的寫入權等同部署權限。** 存放的設定決定每台主機載入哪些元件與 business object 型別，只能給負責部署應用程式的人與工具。
- 缺少設定資料列時主機會停止啟動，並指出是哪一列。主機不會退回讀取檔案。
- 在一台主機儲存的變更，會透過 cache-notify 資料表傳到其他主機。只在註冊服務時讀取的設定（例如元件型別名稱、
  payload 選項）要重新啟動才生效，主機會對每一項變更記錄一則警告。

要把設定與其他定義放進資料庫，用相同的兩個環境變數執行 `polhem-db import`（
[Polhem.DbManager](../../tools/DbManager/README.zh-TW.md#設定放在-common-資料庫) 工具），或以定義資料夾與
`CommonDatabaseOptions.FromConfiguration(configuration)` 呼叫 `DefinitionImporter.Import`。它會在 common 資料庫與資料表
不存在時建立、拒絕主機同樣會拒絕的值，並只取代有變動的定義。

設計與理由見 [ADR-069](../../maintainers/adr/adr-069-settings-from-the-common-database.md)。

`AddJsonRpcServer` 來自 `Polhem.JsonRpc.AspNetCore`，沿用 `AddPolhemFramework` 註冊的 JSON-RPC 選項；`MapJsonRpc`
把它們發布在 `POST /api`。

### 沒有 ASP.NET Core 的宿主（在行程內執行後端的桌面 head）

框架會註冊 hosted service（保留 progId 註冊、cache-notify 輪詢器、session 清理、背景稽核寫入器），因此要建立
generic host 並啟動它。這需要 `Microsoft.Extensions.Hosting` 套件。

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Polhem.Api.Client;
using Polhem.Core;
using Polhem.Definition;
using Polhem.Hosting.DependencyInjection;

var paths = new PathOptions { DefinePath = definePath };
var settings = SystemSettingsLoader.Load(paths);
SysInfo.Initialize(settings.CommonConfiguration);

var builder = Host.CreateApplicationBuilder();
builder.Services.AddPolhemFramework(settings.BackendConfiguration, paths);
builder.Services.AddPolhemPayload(settings.CommonConfiguration.ApiPayloadOptions, settings.CommonConfiguration.IsDebugMode);
using var host = builder.Build();
await host.StartAsync();

// 行程內 client 接受後端服務提供者，而不是端點 URL。它和遠端 client 一樣需要登入。
var client = PolhemApiClient.CreateLocal(host.Services);
var login = await client.System.LoginAsync(companyId, userId, password);
```

建立在 [`Polhem.UI.ApiBridge`](../Polhem.UI.ApiBridge/README.zh-TW.md) 上的單一使用者 head 則把 `host.Services`
指派給 `ClientInfo.LocalServiceProvider`，行程內的 `ClientInfo.ApiClient` 會派遣到它。

### 初始化資料庫

主機可以從自己的命令列建立資料庫、建立資料表並建立第一位管理員。在建好主機之後、啟動之前檢查 `db` 指令：

```csharp
if (DatabaseCommandLine.TryRun(host.Services, args) is int exitCode) return exitCode;
```

之後 `dotnet run -- db create`、`db upgrade`、`db seed-admin --company <id>` 與其他 `db` 指令就會在不啟動主機的情況下執行。
`dotnet run -- db` 不帶指令時會列出全部指令；各指令的使用時機見 [DatabaseSettings 指引](../../docs/zh-TW/database/database-settings-guide.md#7-初始化新部署)。

## 設計慣例

- **組合根** — DI 註冊集中於此，與 HTTP 端點（由 `Polhem.JsonRpc.AspNetCore` 提供）分離
- **不依賴 ASP.NET Core** — 只引用 `Microsoft.Extensions.DependencyInjection` 與 `Microsoft.Extensions.Hosting` 的抽象套件，非 web 宿主也能註冊框架而不必拉進整個 web stack
- **以型別名稱替換實作** — `BackendComponents`（位於 `SystemSettings.xml`）列出的服務，例如 `IDefineAccess`、`ISessionInfoService`、`ICacheDataSourceProvider` 與 `RepositoryFactory`，可在那裡指定型別加以替換；留空代表框架預設。型別名稱錯誤會在啟動時失敗，並指出是哪個設定。其他服務（例如 `IBusinessObjectFactory`）則直接註冊
- **Hosted service 皆為 internal** — 稽核寫入器、cache-notify 輪詢器、過期 session 清理與啟動檢查由 `AddPolhemFramework` 註冊，並透過 `BackendConfiguration` 設定；`IAuditLogSink` 是公開的替換點

## 目錄結構

- `DependencyInjection/`（命名空間 `Polhem.Hosting.DependencyInjection`）：
  - `PolhemFrameworkServiceCollectionExtensions*.cs` -- `AddPolhemFramework` 與其輔助方法
  - `PolhemHostApplicationBuilderExtensions.cs`、`PolhemBackendOptions.cs` -- `AddPolhemBackend` 與其選項
  - `BackendDefaultTypes.cs` -- `BackendComponents` 項目留空時採用的型別名稱
- `ApiKeys/` -- 尚未發出任何 API 金鑰時的啟動警告
- `Audit/` -- `IAuditLogSink` 與內部的稽核寫入器
- `CacheNotify/` -- cache-notify 輪詢器
- `CommonDatabase/` -- 從 common 資料庫讀取設定
- `Database/` -- 啟動時對 `DatabaseSettings` 與租戶的檢查、`db` 指令背後的資料庫初始化，以及把定義資料夾寫入 common 資料庫的 `DefinitionImporter`
- `Session/` -- 過期 session 清理
- `Registry/` -- 啟動時的註冊與警告服務
