<!-- source: en/getting-started/getting-started.md blob: 66f64ea0eac3201155f20333419ec4954fd05b41 -->
# 快速上手

[English](../../en/getting-started/getting-started.md) · [← 文件索引](../README.md)

> 從一個空資料夾建出第一個 Polhem 後端：安裝套件、備妥 `DefinePath`、接好 DI 容器、發布 JSON-RPC 端點、加一個商業物件，再由用戶端呼叫。

本文帶你建**自己的專案**。若你只想先看框架跑起來、還不想動手寫，repo 的 [`samples/`](../../../samples/README.zh-TW.md) 有控制項 DemoCenter，[`apps/Polhem.Northwind`](../../../apps/Polhem.Northwind/README.zh-TW.md) 則是完整應用。

若想跳過這些接線、直接從已接好的專案開始，請用範本：`dotnet new install Polhem.Templates`，再
`dotnet new polhem-avalonia -n MyApp --database Sqlite`，或改用其中一個 Blazor 範本（見 [Polhem.Templates](../../../tools/Polhem.Templates/README.zh-TW.md)）。
本頁說明的就是 `polhem-avalonia` 與 `polhem-blazor-wasm` 的 JSON-RPC 伺服器替你設定好的內容。

每個步驟都連向深入說明該主題的文件。本頁只給最小可跑的內容，不重複那些文件已寫的東西。

---

## 前置需求

- **.NET SDK 10.0.400 以上**。`Polhem.Definition` 套件中的分析器需要這一版的編譯器。
- **一個資料庫**。SQL Server、PostgreSQL、MySQL、Oracle、SQLite 皆可。SQLite 不需架設伺服器，以下即以它示範。

## 1. 建專案並安裝套件

```bash
dotnet new web -o MyApp.Server
cd MyApp.Server
dotnet add package Polhem.Hosting
dotnet add package Polhem.JsonRpc.AspNetCore --version 1.4.0
dotnet add package Polhem.Db
dotnet add package Microsoft.Data.Sqlite
```

`Microsoft.Data.Sqlite` 是下文所用 SQLite 資料庫的 ADO.NET driver。框架本身不附任何 driver；
步驟 3 列出各資料庫對應的套件。

**該選哪些 host 套件？** `Polhem.Hosting` 是組合根，`Polhem.JsonRpc.AspNetCore` 以 HTTP 提供 API；請使用 Polhem 套件所相依的版本，因為它們相依 `Polhem.JsonRpc` 套件的單一確切版本。若你的 host 不是 ASP.NET Core —— WinForms、WPF、Console、Worker Service —— 只參考 `Polhem.Hosting`，並略過步驟 5。

## 2. 備妥 `DefinePath`

框架從一個 XML 定義檔目錄（`DefinePath`）啟動。它的預設集 —— `SystemSettings.xml`、`DatabaseSettings.xml`、`DbCategorySettings.xml` 等設定檔、`st_*` TableSchema，以及框架隨附的表單與其語系資源 —— 以嵌入資源形式放在 `Polhem.Definition.dll`；`dotnet polhem defines list` 會列出完整清單。在專案資料夾下把它們展開一次：

```bash
dotnet tool install -g Polhem.Cli
dotnet polhem defines materialize --path ./Define
```

預設 skip-existing，重跑不會覆蓋你自己的修改。同一動作也可用程式呼叫 `Polhem.Definition.Defaults.MaterializeTo(...)`。

接著編輯 `./Define` 下的 `DatabaseSettings.xml`。

保護 `SystemSettings.xml` 中其他金鑰的主金鑰（master key）不在任何定義檔裡設定，而是由宿主決定從哪裡來（步驟 4）。
預設是環境變數 `POLHEM_MASTER_KEY`，本文改用金鑰檔。

**`DatabaseSettings.xml`** —— 加入資料庫。本文用到的框架資料表都屬於 `common` 類別，
因此一筆 `common` 項目就夠了：

```xml
<DatabaseSettings>
  <Items>
    <DatabaseItem Id="common" CategoryId="common" DatabaseType="SQLite"
                  ConnectionString="Data Source=myapp.db" />
  </Items>
</DatabaseSettings>
```

→ 每個定義檔各管什麼：[定義檔全景](../definitions/definition-files-overview.md)。完整檔案清單與使用端擴充規則：[框架保留命名](../reference/framework-reserved-names.md)。

## 3. 註冊資料庫方言

框架不強迫每個 host 都拉進所有 ADO.NET driver，因此你用哪個方言就明確註冊哪個：

```csharp
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers.Sqlite;
using Polhem.Definition.Database;
using Microsoft.Data.Sqlite;

DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());
```

只有 SQLite 需要框架自己的 `SqliteProviderFactory` 包裝，其餘四家直接使用廠商的 factory。
各資料庫的實際型別：

| `DatabaseType` | ADO.NET provider factory | Dialect factory | NuGet 套件 |
|----------------|--------------------------|-----------------|-----------|
| `SQLServer` | `SqlClientFactory.Instance` | `SqlDialectFactory` | `Microsoft.Data.SqlClient` |
| `PostgreSQL` | `NpgsqlFactory.Instance` | `PgDialectFactory` | `Npgsql` |
| `MySQL` | `MySqlConnectorFactory.Instance` | `MySqlDialectFactory` | `MySqlConnector` |
| `Oracle` | `OracleClientFactory.Instance` | `OracleDialectFactory` | `Oracle.ManagedDataAccess.Core` |
| `SQLite` | `new SqliteProviderFactory(SqliteFactory.Instance)` | `SqliteDialectFactory` | `Microsoft.Data.Sqlite` |

各 dialect factory 位於 `Polhem.Db.Providers.<Vendor>`，`using` 要跟著換。以 SQL Server 為例：

```csharp
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers.SqlServer;
using Polhem.Definition.Database;
using Microsoft.Data.SqlClient;

DbProviderRegistry.Register(DatabaseType.SQLServer, SqlClientFactory.Instance);
DbDialectRegistry.Register(DatabaseType.SQLServer, new SqlDialectFactory());
```

## 4. 接線 DI 容器

完整的 `Program.cs`，開頭就是步驟 3 的兩行註冊：

```csharp
using Microsoft.Data.Sqlite;
using Polhem.Core;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Providers.Sqlite;
using Polhem.Db.Schema;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Security;
using Polhem.Definition.Storage;
using Polhem.Hosting.DependencyInjection;
using Polhem.JsonRpc.AspNetCore;

DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());

var builder = WebApplication.CreateBuilder(args);

var paths = new PathOptions { DefinePath = "./Define" };
var settings = SystemSettingsLoader.Load(paths);

SysInfo.Initialize(settings.CommonConfiguration);

builder.Services.AddPolhemFramework(
    settings.BackendConfiguration,
    paths,
    new PolhemFrameworkOptions
    {
        MasterKeyProvider = new FileMasterKeyProvider(Path.Combine(paths.DefinePath, "Master.key"), autoCreate: true),
    });
builder.Services.AddPolhemPayload(
    settings.CommonConfiguration.ApiPayloadOptions,
    settings.CommonConfiguration.IsDebugMode);

builder.Services.AddJsonRpcServer();
builder.Services.AddPolhemApiKeyGateCheck();

var app = builder.Build();

// 建立 common 類別中尚不存在的框架資料表。
var defineAccess = app.Services.GetRequiredService<IDefineAccess>();
var connectionManager = app.Services.GetRequiredService<IDbConnectionManager>();
var common = defineAccess.GetDbCategorySettings().Categories!["common"];
var schemaBuilder = new TableSchemaBuilder("common", defineAccess, connectionManager);
foreach (var table in common.Tables!)
    schemaBuilder.Execute("common", table.TableName);

app.MapJsonRpc("/api");
app.Run();
```

- `SysInfo.Initialize` 設定的是請求處理時會讀的全程序值（除錯旗標、允許的型別命名空間），要在 host 開始服務之前
  呼叫。`AddPolhemPayload` 註冊設定檔指名的 payload 壓縮器與加密器。
- **框架不會替你建資料表。** 即使是匿名呼叫，也會讀 `st_api_key` 來檢查 `X-Api-Key` 標頭（資料表還不存在時視為
  尚未發出任何金鑰，任何非空值都會通過；因其他原因查詢失敗時，呼叫會被拒絕）；cache-notify 輪詢器則會讀 `st_cache_notify`。上面的迴圈建立
  `DbCategorySettings.xml` 在 `common` 底下登記的每一張表，之後每次啟動再依 TableSchema 把它們調整一致。
  實際的應用程式也用同樣方式建自己的資料表，每個資料庫一個 `TableSchemaBuilder`
  （見[資料庫 Schema 升級](../database/database-schema-upgrade.md)）。
- `AddPolhemApiKeyGateCheck` 會在尚未發出任何 API key 時，於啟動時記錄一筆 log（Development 環境為警告，其他環境為
  錯誤）。它在 host 啟動時（`app.Run()`）讀 `st_api_key`，那時上面的資料表已經建好。只有以 HTTP 提供 API 的 host 需要它。
- `FileMasterKeyProvider` 搭配 `autoCreate: true`，第一次啟動會寫出 `Define/Master.key`，之後每次啟動都讀同一把金鑰。
  這個檔案不要放進版本控制。不傳 `PolhemFrameworkOptions` 時，宿主改讀環境變數 `POLHEM_MASTER_KEY`，正式部署用的就是這種方式。
  會自動建立金鑰的 `EnvironmentMasterKeyProvider` 只把金鑰存在該程序的環境變數中，因此每次啟動都是不同的金鑰，
  先前以舊金鑰加密的值從此無法解密；只在用完即丟的示範中使用。
- 同一套部署的所有後端主機必須使用同一把主金鑰：共用設定裡的加密金鑰與資料庫密碼都是用它加密的。
  其他提供方式（包括自行實作的 `IMasterKeyProvider`）見 `Polhem.Hosting` 的 README；多台主機如何改從 common 資料庫
  讀同一份設定、不必每台各放一份檔案，也寫在那裡。
- `./Define` 與 `Data Source=myapp.db` 都相對於工作目錄，所以請在專案資料夾下啟動伺服器。

→ 啟動流程圖與 `AddPolhemFramework` 註冊了什麼：[端到端開發指引 § 框架初始化順序](../guides/development-cookbook.md#框架初始化順序)。順序背後的限制：[開發限制與反模式 § 初始化順序限制](../architecture/development-constraints.md#初始化順序限制)。

## 5. 發布 JSON-RPC 端點

步驟 4 的兩個呼叫就是整個端點：`AddJsonRpcServer()` 沿用 `AddPolhemFramework` 註冊的 JSON-RPC 選項，
`app.MapJsonRpc("/api")` 把它們對應到路由。不需要撰寫 controller。

`POST /api` 現在已能接受 JSON-RPC 2.0 請求。若要對每次呼叫執行自己的檢查，加入 filter：
`AddJsonRpcServer(options => options.Filters.Add(new MyFilter()))`。它在框架自己的檢查之內執行。

## 6. 寫第一個商業物件

商業物件以 **progId** 定位。框架保留了 `System`、`AuditLog`、`AuditRule`、`PermissionModel`、`Role` 與 `User`（`ReservedProgIds`）；其他 progId 一律走 form business object 派發，故繼承 `FormBusinessObject` 並比照其建構子簽章。程式碼放在 `BusinessObjects/EchoBusinessObject.cs`：

```csharp
using Polhem.Business;
using Polhem.Business.Form;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Security;

namespace MyApp.Server.BusinessObjects;

public class EchoArgs : BusinessArgs
{
    public string Message { get; set; } = string.Empty;
}

public class EchoResult : BusinessResult
{
    public string Response { get; set; } = string.Empty;
}

public class EchoBusinessObject : FormBusinessObject
{
    public EchoBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall)
    {
    }

    [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
    public virtual EchoResult Echo(EchoArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new EchoResult { Response = $"echo: {args.Message}" };
    }
}
```

`[ApiAccessControl]` 決定該方法是否對外可達、以及其保護等級：沒有任何屬性涵蓋的方法，呼叫時會被拒絕，analyzer POLHEM3001 也會在建置時對這種方法發出警告。`Public` + `Anonymous` 不需 access token 也不需加密握手 —— 適合當第一次呼叫，**不適合**用在真實資料上。

progId 與型別的綁定寫在 `ProgramSettings.xml` —— 它是全框架的型別註冊表，不需要寫任何解析程式碼。這個檔案已由第 2 步寫入；在 `Define/ProgramSettings.xml` 的 `Items` 加入這一筆：

```xml
<ProgramItem ProgId="Echo" DisplayName="Echo"
             BusinessObject="MyApp.Server.BusinessObjects.EchoBusinessObject, MyApp.Server" />
```

`BusinessObject` 是組件限定型別名；不寫時，該 progId 使用框架預設的 `FormBusinessObject`。同一筆還可用
`Repository` 屬性綁定專屬的 Repository，兩個屬性彼此獨立。

**不論有沒有自訂邏輯，每張表單都要寫進來。** 讀取或儲存記錄的表單要宣告它提供的動作，例如
`Actions="Create Read Update Delete"`，還要授權給角色；檔案沒有列出、或沒有宣告 `Actions` 的表單，這類呼叫一律被拒絕。
`Echo` 沒有宣告，因為它唯一的方法是匿名的，也不碰任何記錄。

啟動時框架會補上檔案中缺少的保留 progId 並寫回檔案（檔案不存在時就建立它），所以第一次執行後，
你會在 `Echo` 旁邊看到 `System`、`AuditLog`、`AuditRule`、`PermissionModel`、`Role` 與 `User`。詳見 [ADR-034](../../../maintainers/adr/adr-034-progid-type-registry.md)。

→ `Args` / `Result` 的命名規則與契約三層分離：[API ↔ BO 契約設計](../api/api-bo-contract-design.md)。哪些方法該放介面：[開發限制與反模式](../architecture/development-constraints.md)。

## 7. 由用戶端呼叫

以固定埠號啟動伺服器（`dotnet new web` 會在 `launchSettings.json` 隨機挑一個埠號）：

```bash
dotnet run --urls http://localhost:5050
```

.NET 端使用 `Polhem.Api.Client`，放在另一個專案：

```bash
dotnet new console -o MyApp.Client
cd MyApp.Client
dotnet add package Polhem.Api.Client
```

`Program.cs`：

```csharp
using Polhem.Api.Client;
using Polhem.JsonRpc.Payload;

var client = PolhemApiClient.CreateRemote("http://localhost:5050/api", apiKey: "my-demo-key");

var result = await client.Form("Echo").ExecuteAsync<EchoResponse>(
    "Echo",
    new EchoRequest { Message = "hello" },
    PayloadFormat.Plain);

Console.WriteLine(result.Response);

public class EchoRequest
{
    public string Message { get; set; } = string.Empty;
}

public class EchoResponse
{
    public string Response { get; set; } = string.Empty;
}
```

`dotnet run` 會印出 `echo: hello`。

用戶端的 request / response DTO 請與伺服端的 `Args` / `Result` 分開宣告 —— 這才是第三方整合者看到契約的樣子，也能讓 wire 形狀誠實反映實際約定。

每次呼叫都帶 `X-Api-Key` 標頭。尚未發出任何 API key 時（`st_api_key` 中沒有啟用的 key），任何非空值都會被接受，
這正是 `AddPolhemApiKeyGateCheck` 在啟動時警告的狀況。一旦發出 key，就只接受已發出的 key。
→ [API 金鑰管理](../security/api-key-management.md)。

`PayloadFormat.Plain` 對應上面宣告的 `Public` + `Anonymous`。需要認證或加密的方法都得先 `Login`（`client.System.LoginAsync`），由它發出 access token，並透過 RSA 握手交付 session 加密金鑰；client 會保存兩者，它發出的每個連接器都以此呼叫。登入時要指名公司，而公司的帳號存在它的公司資料庫，所以還需要本文沒有設定的部分：`company` 類別的 `DatabaseItem`、它的資料表（`db upgrade`），以及一家公司與它的第一位使用者（`db seed-admin`）。→ [初始化新部署](../database/database-settings-guide.md#7-初始化新部署)。

→ 前端無 .NET、以 JavaScript / TypeScript 呼叫：[JSON-RPC 前端整合指引](../api/jsonrpc-frontend-integration.md)。所有對外方法與其存取控制：[API 方法參考](../api/api-method-reference.md)。

## 8. 改用「定義」取代寫程式

上面的 Echo 物件是刻意手寫的 —— 它只是「證明管線通了」的最小單位。**一般 CRUD 完全不需要商業物件**：宣告一份 `FormSchema` 加上對應的 `TableSchema`，在 `ProgramSettings.xml` 登記表單與它的 `Actions`，並授權給角色，框架就會從定義產生 SQL、清單與存檔路徑。

這才是框架真正的重點，起點在此 → [定義檔全景](../definitions/definition-files-overview.md)，接著 [架構總覽](../architecture/architecture-overview.md)。

---

## 接下來讀什麼

| 你想 | 讀 |
|------|-----|
| 先理解設計再往下走 | [架構總覽](../architecture/architecture-overview.md) |
| 知道每個定義檔在管什麼 | [定義檔全景](../definitions/definition-files-overview.md) |
| 走完整條「定義 → API」流程 | [端到端開發指引](../guides/development-cookbook.md) |
| 不寫程式就完成欄位運算與驗證 | [運算式與規則](../definitions/expression-rules.md) |
| 加上認證與權限 | [權限與授權指南](../security/permission-authorization.md) |
| 把定義變更推送到線上資料庫 | [資料庫 Schema 升級](../database/database-schema-upgrade.md) |

若想看幾乎全以定義建成、可實際執行的完整應用，見 [`apps/Polhem.Northwind`](../../../apps/Polhem.Northwind/README.zh-TW.md)。
