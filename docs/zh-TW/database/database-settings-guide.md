<!-- source: en/database/database-settings-guide.md blob: fcf5294797ea09d230895463c151e6831d101a70 -->
# DatabaseSettings 與 DbCategorySettings 指引

[English](../../en/database/database-settings-guide.md) · [← 文件索引](../README.md)

> 本文件說明 Polhem 框架中兩個資料庫相關設定檔的結構、定位、存取方式與運作流程，協助開發者理解設定 → 連線 → 分類路由的完整串接。

## 目錄

1. [概覽](#1-概覽)
2. [DatabaseSettings](#2-databasesettings)
3. [DbCategorySettings](#3-dbcategorysettings)
4. [存取入口與快取](#4-存取入口與快取)
5. [CategoryId 串接](#5-categoryid-串接)
6. [檔案位置與範例](#6-檔案位置與範例)
7. [初始化新部署](#7-初始化新部署)

---

## 1. 概覽

兩個設定檔共同支撐「FormSchema 定義 → 邏輯分類 → 實體連線」的串接。職責分工如下：

| 設定檔 | 回答的問題 | 對應實體 |
|--------|-----------|---------|
| **DatabaseSettings** | 系統有哪些「實體」資料庫連線？ | DatabaseServer（伺服器組態）+ DatabaseItem（連線項目） |
| **DbCategorySettings** | 系統有哪些「邏輯」資料庫分類？分類下登錄哪些表？ | DbCategory（分類）+ TableItem（表登錄） |

### 串接關係圖

```text
FormSchema.CategoryId ─────┐
                           │
                           ├──► DbCategory.Id  (in DbCategorySettings)
                           │       └─ Tables  (該分類登錄的表清單)
DatabaseItem.CategoryId ───┘

DatabaseItem.ServerId  ────► DatabaseServer.Id  (in DatabaseSettings.Servers)
```

關鍵概念：
- **FormSchema.CategoryId** 宣告表單的資料表屬於哪個邏輯分類。設計階段決定 TableSchema 落檔目錄；執行時決定表單的 Repository 經由哪個範圍（`DbScope`）路由（§5.4）
- **DatabaseItem.CategoryId** 用於部署階段：宣告該實體連線屬於哪個邏輯分類，藉此推導「該實體 DB 應建立哪些表」
- **DbCategory** 是兩者共同的對應目標，`Id` 為框架三個分類 `common`、`company`、`log` 之一（[`DbCategoryIds`](../../../src/Polhem.Definition/Database/DbCategoryIds.cs) 常數）；其他值由什麼機制拒絕見 §3.4
- ⚠️ **執行時只用 `DatabaseItem.Id` 查找連線；查找時不會讀取 `DatabaseItem.CategoryId` 與 `DbCategorySettings`**

### 邏輯 vs 實體：對應模型

`DbCategory` 是**純邏輯抽象**，只定義「這個分類包含哪些資料表」；它不對應實體資料庫的數量，也不指定要部署在哪。`DatabaseItem.CategoryId` 與 `DbCategory.Id` 是 **多對一** 關係 —— 同一分類可有多筆 DatabaseItem，常見觸發情境：

- **單一實體載體**（如 `common`）：1 筆 DatabaseItem
- **多租戶切分**（如 `company`）：N 家公司有多筆 DatabaseItem（`company001`、`company002`...），各對應一家公司的實體 DB
- **時間封存切分**（如 `log`）：依年份切分有多筆 DatabaseItem（`log_2024`、`log_2025`...），各對應該年份獨立的實體 DB
- 兩種切分維度可疊加（如某分類同時依公司 + 年份切分）

多筆 DatabaseItem 可指向同一個實體 DB（合併部署），也可各自指向獨立實體 DB（分散或多載體部署）。

四種典型部署狀況（皆以三個邏輯分類 common / company / log 為例）：

**狀況 1：合併部署（單一實體資料庫包含全部三類）**

```text
DatabaseSettings.Items (3 筆)                                     實體資料庫 (1 個)
─────────────────────────────                                     ────────────────
DatabaseItem  Id="common"   CategoryId="common"   DbName=erp ──┐
DatabaseItem  Id="company"  CategoryId="company"  DbName=erp ──┼──► erp（含 common 與 company 表、
DatabaseItem  Id="log"      CategoryId="log"      DbName=erp ──┘     ft_project 等業務表，
                                                                     以及 st_log_* log 表）
```

> `st_log_*` = 框架 opt-in 的 log 表 —— 稽核軌跡（`st_log_login`、`st_log_change`、`st_log_access`）加上執行異常記錄（`st_log_anomaly_api`、`st_log_anomaly_db`）；後續情境圖以「log tables」略稱。「common tables」與「company tables」同理，指登錄在該分類下的框架表。各分類的表列在 [`src/Polhem.Definition/Defaults/DbCategorySettings.xml`](../../../src/Polhem.Definition/Defaults/DbCategorySettings.xml)；另見 [框架保留命名 §1](../reference/framework-reserved-names.md#1-系統表st_)。

**狀況 2：分散部署（三個實體資料庫，各對應一個邏輯分類）**

```text
DatabaseSettings.Items (3 筆)                       實體資料庫 (3 個)
─────────────────────────────                       ────────────────
DatabaseItem  Id="common"   CategoryId="common"   DbName=erp_common  ──► erp_common  (common tables)
DatabaseItem  Id="company"  CategoryId="company"  DbName=erp_company ──► erp_company (company tables、ft_project)
DatabaseItem  Id="log"      CategoryId="log"      DbName=erp_log     ──► erp_log     (log tables)
```

**狀況 3：多租戶部署（共用分類各 1 筆 + company 分類每家公司 1 筆）**

```text
DatabaseSettings.Items (2 + N 筆)                   實體資料庫 (2 + N 個)
─────────────────────────────                       ────────────────
DatabaseItem  Id="common"      CategoryId="common"   ──► erp_common
DatabaseItem  Id="company001"  CategoryId="company"  ──► company001  (company tables、ft_project)
DatabaseItem  Id="company002"  CategoryId="company"  ──► company002  (company tables、ft_project)
DatabaseItem  Id="company003"  CategoryId="company"  ──► company003  (company tables、ft_project)
   ⋮          (每家公司一筆)
DatabaseItem  Id="log"         CategoryId="log"      ──► erp_log
```

每家公司的 `companyXXX` 實體 DB 表結構完全相同（皆來自 `DbCategory["company"].Tables`），但資料各自獨立。公司使用哪一筆並不是由公司 Id 推導：每家公司在 `st_company` 的那一列，以 `company_database_id` 欄位指定它使用的項目。

**狀況 4：log 按年封存（log 分類每年一筆）**

```text
DatabaseSettings.Items (2 + Y 筆)                   實體資料庫 (2 + Y 個)
─────────────────────────────                       ────────────────
DatabaseItem  Id="common"     CategoryId="common"   ──► erp_common
DatabaseItem  Id="company"    CategoryId="company"  ──► erp_company
DatabaseItem  Id="log_2024"   CategoryId="log"      ──► log_2024  (log tables)
DatabaseItem  Id="log_2025"   CategoryId="log"      ──► log_2025  (log tables)
DatabaseItem  Id="log_2026"   CategoryId="log"      ──► log_2026  (log tables)
   ⋮          (每年新增一筆)
```

每年的 `log_YYYY` 實體 DB 表結構完全相同（皆來自 `DbCategory["log"].Tables`），業務寫入時用當前年份對應的 DatabaseId，查詢可跨多筆 DatabaseItem 聚合。狀況 3 與 4 可疊加（如業務上同時依公司 + 年份切分）。

> ⚠️ 按年的項目服務的是**應用程式自有**、由應用程式自行路由的 log 表（§5.4）。框架自己的 `st_log_*` 讀寫走 `DbScope.Log`，一律解析到 `Id="log"` 那一筆；開啟 `AuditLogOptions` 的部署除了 `log_YYYY` 項目之外，還需要這一筆。

業務程式對部署形態無感：永遠透過 `IDatabaseSettingsProvider.GetItem(databaseId)`（DI ctor 注入）取連線。差異只在業務層怎麼決定要傳哪個 `databaseId`：

- 狀況 1、2：固定對照（分類 → DatabaseId）
- 狀況 3：由 session 的公司查得：`SessionInfo.CompanyId` → `ICompanyInfoService` → `CompanyInfo.CompanyDatabaseId`（§5.4）
- 狀況 4：由應用程式依當前年份為自己的 log 表推導（如 `$"log_{DateTime.UtcNow.Year}"`），跨年查詢需聚合多筆

**狀況可任意組合**：以上四種僅為典型基本模式，實際部署可依成本 / 效能 / 維運考量任意組合。例如多租戶情境下，為避免「log 集中所有租戶」造成效能瓶頸，可改採「**每租戶的 company 與 log 共用同一實體 DB**」：

```text
DatabaseSettings.Items                                實體資料庫
─────────────────────────                             ────────
DatabaseItem  Id="common"           CategoryId="common"   ──► erp_common
DatabaseItem  Id="company001"       CategoryId="company"  ──┐
DatabaseItem  Id="log_company001"   CategoryId="log"      ──┴► company001  (含 ft_* 與 log_* 兩類表)
DatabaseItem  Id="company002"       CategoryId="company"  ──┐
DatabaseItem  Id="log_company002"   CategoryId="log"      ──┴► company002  (含 ft_* 與 log_* 兩類表)
   ⋮          (每家公司 2 筆 DatabaseItem，共用同一實體 DB)
```

每家公司 2 筆 DatabaseItem，分別宣告 company 與 log 分類，但 DbName 指向同一實體 DB —— 實體 DB 內同時包含 ft_* 與 log_* 兩類表。log 資料隨租戶分散，避免跨租戶集中。與狀況 4 相同，這只適用於應用程式自行路由的 log 表：框架的 `st_log_*` 表仍在唯一的 `Id="log"` 那一筆，因為 `CompanyInfo` 沒有各公司專屬的 log 資料庫 Id。

關鍵觀念：**邏輯分類與實體部署是兩個獨立維度，可任意組合**。設計時依資料量、查詢模式、維運成本決定切分策略。框架自己的路由只用 `common`、`log` 兩筆，以及各公司指定的 `company_database_id`（§5.4）；其他項目由應用程式自行路由。

---

## 2. DatabaseSettings

定義位置：[`src/Polhem.Definition/Settings/DatabaseSettings/`](../../../src/Polhem.Definition/Settings/DatabaseSettings/)

### 2.1 階層結構

```text
DatabaseSettings
├── Servers : DatabaseServerCollection   共用伺服器組態（連線範本）
│     └── DatabaseServer
└── Items   : DatabaseItemCollection     實際資料庫連線項目
      └── DatabaseItem
```

### 2.2 DatabaseServer 欄位

定義「共用伺服器組態」，多個 DatabaseItem 可引用同一個 Server 共享連線範本與帳密。

| 欄位 | 型別 | 用途 |
|------|------|------|
| `Id` | string | 伺服器識別碼（Key） |
| `DisplayName` | string | 顯示名稱 |
| `DatabaseType` | DatabaseType | `SQLServer` / `PostgreSQL` 等 |
| `ConnectionString` | string | 連線字串範本，可含 `{@DbName}` / `{@UserId}` / `{@Password}` 佔位符 |
| `UserId` | string | 登入 ID，會替換 `{@UserId}` |
| `Password` | string | 登入密碼，會替換 `{@Password}`；存檔時加密（§2.6） |

### 2.3 DatabaseItem 欄位

定義「實體連線項目」，是執行時實際建立連線的單位。

| 欄位 | 型別 | 用途 |
|------|------|------|
| `Id` | string | 連線識別碼（Key），呼叫端用此 Id 取得連線 |
| `CategoryId` | string | 所屬邏輯分類 Id（對應 `DbCategory.Id`） |
| `DisplayName` | string | 顯示名稱 |
| `DatabaseType` | DatabaseType | `SQLServer` / `PostgreSQL` 等（設定 `ServerId` 時忽略，改用 Server 的值） |
| `ServerId` | string | 引用的 DatabaseServer Id（選用） |
| `ConnectionString` | string | 獨立連線字串（設定 `ServerId` 時忽略） |
| `DbName` | string | 資料庫名稱，會替換 `{@DbName}` |
| `UserId` | string | 登入 ID（覆蓋 Server 設定） |
| `Password` | string | 登入密碼（覆蓋 Server 設定）；存檔時加密（§2.6） |

> 📌 **DatabaseItem 與邏輯分類為多對一關係**：`CategoryId` 為單一字串而非集合，每筆 DatabaseItem 只屬於一個分類；但**同一分類可有多筆 DatabaseItem**，常見觸發情境包括多租戶切分（如 company 每家公司一筆）、時間封存切分（如 log 每年一筆）等。詳見 [§1 邏輯 vs 實體：對應模型](#邏輯-vs-實體對應模型)。

### 2.4 Server 與 Item 的選擇

兩種使用模式：

- **引用 Server**：`DatabaseItem.ServerId` 指定 Server，連線字串範本與 `DatabaseType` 來自 Server，Item 只提供 `DbName`、（必要時）覆寫 `UserId` / `Password`。適合多個 Item 共用同一台伺服器、多個 DB 的場景。`ServerId` 指向不存在的 Server 時，載入檔案不會發現；要到第一次為該 Item 建立連線時才失敗
- **獨立設定**：Item 的 `ServerId` 留空，直接在 Item 上指定 `ConnectionString`、`UserId`、`Password`。適合單一連線或連線設定差異大的場景

### 2.5 連線字串範本替換

連線字串中可使用三個佔位符，框架在建立連線時會替換（[`ConnectionStringTemplate.Resolve`](../../../src/Polhem.Db/Manager/ConnectionStringTemplate.cs)）：

| 佔位符 | 替換來源 |
|--------|---------|
| `{@DbName}` | `DatabaseItem.DbName` |
| `{@UserId}` | `DatabaseItem.UserId`（為空則 fallback `DatabaseServer.UserId`） |
| `{@Password}` | `DatabaseItem.Password`（為空則 fallback `DatabaseServer.Password`） |

範本會先解析成連線字串，再以 `DbConnectionStringBuilder` 寫回，因此替換進去的值會依連線字串語法加上引號：含 `;` 或 `=` 的密碼仍是單一值，不會提前結束該組鍵值。佔位符比對不分大小寫，也可以出現在值的中間（例如 `Data Source=file:app_{@DbName}.db`）。值為空的佔位符會原樣保留。由於含佔位符時整個字串會被重寫，關鍵字可能變成小寫、值可能加上引號；兩者都是正常的連線字串語法。

範例：
```xml
<DatabaseServer Id="sql_main" DatabaseType="SQLServer"
                ConnectionString="Server=sql.example;Database={@DbName};User ID={@UserId};Password={@Password};" />
<DatabaseItem Id="company_main" CategoryId="company" ServerId="sql_main"
              DbName="erp_company" UserId="erp_user" Password="..." />
```

### 2.6 Password 加密

`DatabaseServer.Password` 與 `DatabaseItem.Password` 在 `DatabaseSettings.xml` 中以加密形式儲存。只有這兩個欄位會加密：檔案其餘內容（包括連線字串範本、`DbName`、`UserId`）都是明文，所以密碼不要寫進 `ConnectionString`，而是透過 `{@Password}` 提供。

- **加密方式**：AES-CBC-HMAC，金鑰為 `SystemSettings` 的 `ConfigEncryptionKey`（位於 `BackendConfiguration.SecurityKeySettings`，本身以主金鑰加密儲存）。`AddPolhemFramework` 將它解密後，經建構子傳給 `CacheDefineAccess`
- **儲存格式**：`enc:` + Base64 編碼的密文
- **時機**：由 `CacheDefineAccess` 呼叫 cryptor，而不是 XML 序列化器：
  - `SaveDatabaseSettings` 在副本上將所有明文 Password 加密（`EncryptInPlace`）並寫出該副本；傳入的執行個體仍保留明文密碼。已經以 `enc:` 開頭的值原樣通過
  - `GetDatabaseSettings` 將 `enc:` 開頭的 Password 解密（`DecryptInPlace`）。解密失敗的值（Base64 錯誤、HMAC 不符）會變成空字串。手動寫進檔案的明文密碼照原樣使用，直到透過 `SaveDatabaseSettings` 存檔前都維持明文
- **沒有金鑰時**：若 `ConfigEncryptionKey` 為空，跳過加解密：密碼以明文儲存，`enc:` 值也不會被解密。只要設定中有任何密碼，`CacheDefineAccess` 會在第一次載入時、以及每次存檔時記錄一筆警告。僅限開發環境使用

實作位置：[`DatabaseSettingsCryptor.cs`](../../../src/Polhem.Definition/Settings/DatabaseSettings/DatabaseSettingsCryptor.cs) `EncryptInPlace` / `DecryptInPlace`。

### 2.7 SQLite 檔案路徑

SQLite 的相對路徑以程序的工作目錄解析，所以伺服器、第二個前端與 `polhem-db` 工具若從不同資料夾啟動，各自會開到不同的檔案。
請使用絕對路徑，或把檔案放在 `|DataDirectory|` 底下：

```xml
<DatabaseItem Id="common" CategoryId="common" DatabaseType="SQLite"
              ConnectionString="Data Source=|DataDirectory|app.db" />
```

Microsoft.Data.Sqlite 會把 `|DataDirectory|` 前綴換成應用程式定義域的 `DataDirectory` 值。
`AddPolhemBackend` 與 `polhem-db` 會把這個值設為存放定義資料夾的那個資料夾（`app/Define` 對應 `app`），宿主已經設定過時則保留原值，
因此讀取同一份定義的每個程序都會開到同一個檔案（[`DataDirectory`](../../../src/Polhem.Hosting/Database/DataDirectory.cs)）。
沒有呼叫 `AddPolhemBackend`、也沒有自行設定的宿主，會得到提供者的預設值：它自己的建置輸出資料夾。

---

## 3. DbCategorySettings

定義位置：[`src/Polhem.Definition/Settings/DbCategorySettings/`](../../../src/Polhem.Definition/Settings/DbCategorySettings/)

### 3.1 階層結構

```text
DbCategorySettings
└── Categories : DbCategoryCollection
      └── DbCategory
            └── Tables : TableItemCollection
                  └── TableItem
```

### 3.2 DbCategory 欄位

| 欄位 | 型別 | 用途 |
|------|------|------|
| `Id` | string | 分類識別碼（Key），FormSchema / DatabaseItem 透過此 Id 對應 |
| `DisplayName` | string | 顯示名稱（如「Common database」） |
| `Tables` | TableItemCollection | 該分類下登錄的表清單 |

### 3.3 TableItem 欄位

| 欄位 | 型別 | 用途 |
|------|------|------|
| `TableName` | string | 資料表名稱（Key） |
| `DisplayName` | string | 顯示名稱（如「用戶」） |

`Tables` 子節點是**哪些表屬於該分類的登錄表**。部署步驟讀它來決定要在該分類的資料庫建立哪些表（§5.3）；表單的資料表沒有登錄在表單所屬分類下時，analyzer POLHEM2001 會發出警告（見 [Analyzer 規則](../reference/analyzer-rules.md)）。執行時不會讀取它，表結構本身則來自 `TableSchema` 與 `FormSchema` 檔案。

### 3.4 三個分類

框架只認得三個邏輯分類，即 [`DbCategoryIds`](../../../src/Polhem.Definition/Database/DbCategoryIds.cs) 的常數：

| 分類 Id | 用途 | 範例 |
|---------|------|------|
| `common` | 共用資料庫 — 跨公司共用的系統表 | `st_session`、`st_company`、`st_tenant` |
| `company` | 公司資料庫 — 業務資料、各公司獨立 | `st_user`、`st_department`、`st_employee`、`ft_project` 等業務表 |
| `log` | 日誌資料庫 — 寫入頻繁的稽核軌跡與執行異常記錄 | `st_log_login`、`st_log_change`（opt-in）、應用程式的 log 表 |

框架自己的表及其所屬分類列在框架隨附的 [`src/Polhem.Definition/Defaults/DbCategorySettings.xml`](../../../src/Polhem.Definition/Defaults/DbCategorySettings.xml)；請以它為起點，不要手寫框架的表。各表的用途見 [框架保留命名](../reference/framework-reserved-names.md)。

一個表名只屬於一個分類。多個分類可以共用同一個實體資料庫（§1 的情境 1），兩份同名的資料表定義就會成為同一張表的兩種結構。
框架自己的表名遵守這條規則，由 `FrameworkTableNameScopeGateTests` 檢查框架隨附的定義。你自己的表也請取其他分類沒用到的名稱。

表單與 `DbCategory` 不接受其他分類 Id（`DatabaseItem.CategoryId` 則沒有任何機制檢查）：

- 建置時，analyzer POLHEM1001 與 POLHEM1002 會對建置看得到的定義檔中，不屬於這三者的 `FormSchema/@CategoryId` 或 `DbCategory/@Id` 回報錯誤（見 [Analyzer 規則 § 定義檔規則從哪裡讀取](../reference/analyzer-rules.md#定義檔規則從哪裡讀取)）。
- 執行時，為 `CategoryId` 是其他值的表單建立 Repository 會拋出 `InvalidOperationException`（「Unknown schema.CategoryId」）。

自訂的表，包括應用程式自己的 log 表，都登錄在這三個分類之一。

**`common` 為框架契約**：框架的系統服務（session、維運帳號、租戶、公司、API 金鑰、快取通知）連線到固定的 `databaseId = "common"`，所以部署需要一筆 `Id="common"` 的 `DatabaseItem`，慣例上它的 `CategoryId` 也是 `common`。這筆項目寫在 `DatabaseSettings.xml`；設定存放在 common 資料庫時，則由主機從自己的設定加入（§4.1）。以 `AddPolhemFramework` 建立的 host 會在啟動時檢查這一點：它在其他 hosted service 啟動之前呼叫 `IDatabaseSettingsProvider.ValidateRequired()`，沒有 `common` 項目時會拋出 `InvalidOperationException`，host 不會啟動。

`company` 與 `log` 是框架的另外兩個分類。框架在 `log` 提供 opt-in 的 `st_log_*` 表（由 `AuditLogOptions` 控制、預設關閉），並透過 `Id="log"` 那一筆存取（§5.4）。單租戶只有在稽核與異常記錄都停用時，才可以不設 `log` 項目。

---

## 4. 存取入口與快取

### 4.1 統一入口

兩個 settings 都透過 `IDefineAccess`（DI ctor 注入）存取：

```csharp
public class MyService(IDefineAccess defineAccess)
{
    public void Demo()
    {
        // 讀取
        DatabaseSettings dbSettings = defineAccess.GetDatabaseSettings();
        DbCategorySettings catSettings = defineAccess.GetDbCategorySettings();

        // 寫入
        defineAccess.SaveDatabaseSettings(dbSettings);
        defineAccess.SaveDbCategorySettings(catSettings);
    }
}
```

`IDefineAccess` 由 `AddPolhemFramework` 註冊為 singleton，預設 `CacheDefineAccess`，其讀取經由 `IDefineStorage`。兩者皆可透過 XML `Components` 設定替換——把定義移出檔案系統的支援做法是改用資料庫版的 `IDefineStorage`。`DbCategorySettings` 跟著 storage 走。client 端不實作 `IDefineAccess`，而是透過 `ClientDefineAccess` 經 API 取得定義。

`DatabaseSettings` 不跟著 `IDefineStorage` 走。`CacheDefineAccess` 從哪裡讀寫它（以及 `SystemSettings`），取決於主機的設定：

- **檔案（預設）**：`<DefinePath>/DatabaseSettings.xml`（§6.1），與使用哪種 `IDefineStorage` 無關。
- **common 資料庫**：主機的設定指定了 common 資料庫（`Polhem:CommonDatabase`）時，設定是該資料庫 `st_define` 的資料列，由所有指定它的主機共用。存放的 `DatabaseSettings` 只放其他項目：`common` 項目由主機從自己的設定加入，存放的設定裡若有 `common` 項目，主機會停止啟動。以 `polhem-db import` 把設定放進資料庫。

第二種模式的設定方式與規則見[多台主機共用設定](../../../src/Polhem.Hosting/README.zh-TW.md#多台主機共用設定)。

### 4.2 快取機制

兩個 settings 由 DI 註冊的 [`ICacheContainer`](../../../src/Polhem.ObjectCaching/ICacheContainer.cs)（預設實作 `CacheContainerService`）集中持有；持有者即快取物件本身，載入為 cache-miss 時 per-key 惰性載入（底層 `ObjectCache<T>` 於某個 key 首次被要求時呼叫 `CreateInstance()`）：

| 快取 | 持有者 |
|------|--------|
| `DatabaseSettings` | `ICacheContainer.DatabaseSettings`（`DatabaseSettingsCache`） |
| `DbCategorySettings` | `ICacheContainer.DbCategorySettings`（`DbCategorySettingsCache`） |

行為：
- **20 分鐘 sliding expiration**：未存取超過 20 分鐘則重新載入
- **讀取時偵測變更**：讀取時會比對來源與載入時的狀態，有變更就重新載入。檔案來源比對的是檔案最後寫入時間，每筆項目每秒最多檢查一次；從資料庫讀取的設定（資料庫版 storage 中的 `DbCategorySettings`、common 資料庫中的 `DatabaseSettings`）比對的是該項目的 cache-notify 版本。因此在行程外做的修改，是由其後的下一次讀取發現，而不是主動推送
- **存檔即失效**：呼叫 `Save*` 後立即清除對應快取，下次 `Get*` 重新載入

### 4.3 常用查找運算

```csharp
// 取單一連線項目（DI 注入 IDatabaseSettingsProvider）
DatabaseItem item = dbSettingsProvider.GetItem("company_main");

// 取分類下所有表（透過索引器）
DbCategory company = catSettings.Categories!["company"];
foreach (var table in company.Tables!) { ... }
```

`IDatabaseSettingsProvider.GetItem` 在找不到 Id 時拋 `KeyNotFoundException`，呼叫端可依此判斷未知連線。

### 4.4 API 存取限制

| Settings | 可從 API 遠端存取？ |
|----------|-------------------|
| DatabaseSettings | ❌ 否。local call 取得的是檔案原本儲存的內容，密碼仍是 `enc:` 形式 |
| DbCategorySettings | ❌ 否 |

`SystemBusinessObject.GetDefine` 對遠端呼叫者只提供 client 繪製表單與選單所需的定義型別，其他型別一律拒絕；這兩個設定檔都不在清單內。local call（以 `PolhemApiClient.CreateLocal` 建立的行程內 client，例如工具程式）以維運人員登入時可以讀取，公司的 session 與沒有登入的 client 會被拒絕；`ClientDefineAccess.GetDbCategorySettingsAsync` 就是這樣運作。存檔經由 local-only 的 `SaveDefine`，它同樣拒絕公司的 session。允許清單本身寫在 `SystemBusinessObject.GetDefine` 的 XML 文件中。

---

## 5. CategoryId 串接

`CategoryId` 是這套設計的**核心關聯鍵**，貫穿三層：

### 5.1 FormSchema 定義階段

每個 FormSchema 必須宣告所屬分類：

```xml
<FormSchema ProgId="Project" CategoryId="company" ...>
  <FormTable TableName="Project" DbTableName="ft_project" ...>
    ...
  </FormTable>
</FormSchema>
```

落檔時由 [`CacheDefineAccess.SaveFormSchema`](../../../src/Polhem.ObjectCaching/CacheDefineAccess.cs) 強制檢查 `CategoryId` 非空（透過 [`TableSchemaGenerator.GetCategoryId`](../../../src/Polhem.Definition/Database/TableSchemaGenerator.cs)），否則拋 `InvalidOperationException`。

### 5.2 TableSchema 落檔路徑

FormSchema 衍生的 TableSchema 依 CategoryId 分目錄存放：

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

框架自己的 TableSchema 檔以相同結構隨附於 [`src/Polhem.Definition/Defaults/TableSchema/`](../../../src/Polhem.Definition/Defaults/TableSchema/)。

路徑解析：[`PathOptions.GetTableSchemaFilePath(categoryId, tableName)`](../../../src/Polhem.Definition/PathOptions.cs)（DI ctor 注入）。

### 5.3 部署階段：實體 DB 的表清單推導

`DatabaseItem.CategoryId` 在 schema 部署階段（建立或升級實體資料庫表結構時）使用。框架提供各個零件（分類登錄表、TableSchema 檔，以及 [資料庫 Schema 升級](database-schema-upgrade.md) 說明的 schema 比對與升級 API），也提供逐筆走訪 DatabaseItem 的執行器：`db upgrade`，或在程式中呼叫 `IDatabaseInitializer.UpgradeTables`（§7）。**運算單位是 DatabaseItem**：對每筆 DatabaseItem 各自跑一次推導與建表流程，建到該 DatabaseItem 連線指向的實體 DB 上。

對單筆 DatabaseItem 的推導流程：

1. 讀 `DatabaseItem.CategoryId`（如 `"company"`）
2. 從 `DbCategorySettings.Categories["company"].Tables` 取得該分類下登錄的表清單
3. 對每個 `TableName`，從 `<DefinePath>/TableSchema/company/{TableName}.TableSchema.xml` 取得實體表結構
4. 透過該 DatabaseItem 的連線資訊在實體 DB 上執行 DDL（建表或 schema 升級）

```text
[DatabaseItem]            [DbCategorySettings]              [TableSchema 檔案]
 └─ CategoryId ─────────► DbCategory[id]                    └─ TableSchema/{cid}/{table}.xml
   ("company")             └─ Tables (該分類應有的表清單)        └─ 提供實體表結構
```

由於對每筆 DatabaseItem 獨立推導，兩種部署狀況（單一實體 DB / 多個實體 DB，見 §1）的處理流程完全相同：

- **狀況 1**（3 筆 DatabaseItem 都指向同一個實體 DB）：跑 3 次推導，3 次都連到同一個實體 DB，建出 common / company / log 三類表共存於該 DB
- **狀況 2**（3 筆 DatabaseItem 指向 3 個獨立實體 DB）：跑 3 次推導，分別建到 3 個實體 DB，每個實體 DB 只有對應分類的表

此設計讓 schema 定義（哪些表、表的結構）與實體部署（要不要切分、切幾個 DB）完全解耦。新增一張資料表只需動 `DbCategorySettings.xml` 與對應 FormSchema；改變實體部署切分只需動 `DatabaseSettings.xml` 中各 DatabaseItem 的連線資訊，定義檔不必動。

### 5.4 執行時：資料庫存取

⚠️ **執行時取得連線完全透過 `DatabaseItem.Id`，與 `DbCategorySettings` 完全無關**：

```csharp
DatabaseItem item = dbSettingsProvider.GetItem(databaseId);
// 用 item.ConnectionString / DbName / UserId / Password 建立連線、執行 SQL
```

業務程式存取資料時依「資料屬於哪個邏輯分類」 + 「當前情境（租戶、時間等）」決定要傳哪個 `databaseId`：

| 要存取的資料 | 屬於分類 | 部署情境 | 使用的 DatabaseId |
|------------|---------|---------|------------------|
| common 表（`st_session`、`st_company`…） | common | 任何 | 固定為字串 `"common"`（框架契約：`DatabaseItem.Id == "common"`） |
| company 表（`st_user`、`st_employee`、業務表…） | company | 單一公司 | 該公司 `st_company` 列的 `company_database_id`，通常就是 `CategoryId=company` 的那一筆 |
| company 表 | company | 多租戶 | session 所在公司的 `company_database_id`（`SessionInfo.CompanyId` → `CompanyInfo.CompanyDatabaseId`） |
| 框架 log 表（`st_log_*`） | log | 任何 | 固定為字串 `"log"` |
| 應用程式日誌寫入 | log | 按年封存 | 由應用程式選擇，例如當前年份的 `log_YYYY`（`$"log_{DateTime.UtcNow.Year}"`） |
| 應用程式日誌跨年查詢 | log | 按年封存 | 依查詢年份範圍取多筆 DatabaseId，分別查詢後聚合 |

無論底層是哪種狀況，業務端程式碼都是同一個入口 `IDatabaseSettingsProvider.GetItem(databaseId)`，差異只在「依當前情境推導 databaseId 字串」這一步。

對於 bo repo（BO 層消費的 Repository），框架透過 `IRepositoryDatabaseRouter`（見 [ADR-010 §「後續延伸：執行時路由」](../../../maintainers/adr/adr-010-logical-database-category.md)）統一推導，BO 程式碼不需手寫：

| 來源 | databaseId 推導方式 |
|------|---------------------|
| `DbScope.Common` | 固定字串 `"common"`（不需 session） |
| `DbScope.Log` | 固定字串 `"log"`（不需 session；登入失敗時也能在沒有 session 的情況下寫 audit log） |
| `DbScope.Company` | `SessionInfo.CompanyId`（登入時寫入）→ `CompanyInfo.CompanyDatabaseId`（由 `ICompanyInfoService` 取得） |

BO 方法透過 `BusinessObject.ResolveDatabaseId(DbScope)` 或（FormSchema-driven CRUD 用）`CreateDataFormRepository(progId)` helper 消費 router；後者依 schema 的 `CategoryId` 自動路由。

跨 DatabaseItem 聚合（如 log 跨年查詢）與封存資料的明確存取（如查 `log_2024`）不在預設路由範圍內——業務層在繼承 `RepositoryBase` 的自訂 bo repo 中直接指定目標 databaseId，以 `CreateDbAccess(databaseId)` 取得資料庫存取。除非該 id 正是 repository 自己的公司資料庫，否則這個存取沒有綁定公司，所以只用於不屬於任何公司的資料；公司資料要透過 `CreateDbAccess()`，沒有 session 的程式碼則用 `CreateDbAccess(databaseId, companyId)`，兩者都綁定公司（§5.5）。

`DatabaseItem.CategoryId` 與 `DbCategorySettings` 用於前述的設計階段（5.1–5.2）與部署階段（5.3），查找連線時兩者都不會用到。維運主控台則會在執行中的伺服器讀取 `DatabaseItem.CategoryId`，用來列出新公司可以使用的公司資料庫，並檢查所選的那一個。執行時 BO 方法用 `DbScope`（執行時存取意圖）表達，不再操作 CategoryId 字串；路由只有一處會讀取 CategoryId 字串，就是表單 Repository 將其 schema 的 `CategoryId` 轉成 `DbScope`（§3.4）。

### 5.5 多家公司共用公司資料庫

多家公司可以把同一個 `DatabaseItem` 設為自己的 `company_database_id`：付費客戶各有一個資料庫，試用公司則共用一個，差別只在
它們的代號是否指向同一個項目。公司有自己的資料庫時，公司之間本來就分開；共用時，則由資料列標明自己屬於哪家公司。

- `company` 表單的每張表都帶 `sys_company_id`，存放擁有該列的公司代號（小寫），唯一索引也以它為首欄，所以單號只在同一家
  公司內唯一。`TableSchemaGenerator` 衍生 table schema 時會加上這兩者；單一公司的資料庫也有同樣的欄位，所以把一家公司搬到
  獨立的資料庫只是搬資料，不必改 schema。
- 表單 repository 新增資料列時會寫入 session 所在的公司，讀取、更新、刪除也都限定在該公司。兩個公司表單之間的關聯 JOIN
  同樣會比對公司。
- repository 裡的手寫 SQL 透過 `CreateDbAccess()` 執行，它綁定公司：語句用 `{@CompanyId}` 指定公司，沒有指定的會被拒絕。
  見[為 ProgId 客製 Repository](../guides/development-cookbook.md#為-progid-客製-repository)。
- 公司代號以小寫儲存，最多 10 個 ASCII 英文字母或數字；`Login` 大小寫皆可。

`sys_company_id` 為空的資料列不屬於任何公司，任何公司都看不到。只有一家公司指向該資料庫時，`db upgrade` 會把這些資料列
指派給那家公司（§7）。

設計理由見 [ADR-062](../../../maintainers/adr/adr-062-row-level-tenancy.md)。

### 5.6 租戶與公司集團

每家公司都屬於一個**租戶**，也就是公司所屬的組織；租戶是 common 資料庫中 `st_tenant` 的一筆資料，由 `st_company.tenant_id` 指定。
一家公司的帳號只能進入同一個租戶的其他公司，而且這個租戶必須有**總公司**（`st_tenant.head_company_id`）。這樣的租戶就是**公司集團**。
沒有總公司的租戶，只代表這些公司屬於同一個組織；租戶空白或不存在的公司則是獨立公司。

`SystemSettings.xml` 的一個設定說明這是哪一種部署。部署服務多個客戶時才需要設定：

```xml
<SystemSettings>
  <CommonConfiguration>
    <IsMultiTenant>true</IsMultiTenant>
  </CommonConfiguration>
</SystemSettings>
```

| | `IsMultiTenant` 為 `false`（預設） | `IsMultiTenant` 為 `true` |
|---|---|---|
| 適用 | 一個組織為自己的公司執行 Polhem | 一個部署服務多個客戶 |
| 租戶 | 一個，代號 `default`，由框架建立 | 每個客戶一個，由維運人員先建立 |
| 新增公司 | 歸入這個租戶 | 必須指定既有的租戶 |
| `db upgrade` 遇到沒有租戶的公司 | 歸入這個租戶 | 各自建立一個租戶，代號與名稱和公司相同 |
| `st_tenant` 有多個租戶 | 主機說明原因並拒絕啟動 | 正常情況 |

維運主控台沒有修改這個設定的頁面：請在主機讀取 `SystemSettings` 的位置修改（§4.1），主機重新啟動後生效。它只決定租戶如何管理，不決定誰能進入哪家公司；後者完全依租戶判斷。

> **升級已經服務多個客戶的部署：** 執行 `db upgrade` **之前**，先把 `IsMultiTenant` 設為 `true`，否則所有公司會歸入同一個租戶。
> 若已經發生，請改為 `true` 並重新啟動，再把每個客戶的公司移到各自的租戶。

**指定總公司。** 使用 `db seed-admin --head-company`（[§7](#7-初始化新部署)），對已存在的公司也適用；或使用維運主控台：
`IsMultiTenant` 為 `true` 時在**租戶**頁，否則在**公司**頁上方。主控台呼叫 `SetTenantHeadCompany`（見[API 方法參考](../api/api-method-reference.md)）。變更不需要重新啟動，其他伺服器在輪詢後生效。

**管理租戶。** `IsMultiTenant` 為 `true` 時，維運人員在主控台的**租戶**頁新增租戶與改名，並在**公司**頁把公司移到另一個租戶。

**不能變更的項目。** 租戶的代號不能變更，租戶也不能刪除。只要授權還在（停用的也算），以下兩種變更都會被拒絕：把租戶的總公司換成別家或清空，
以及把授權所進入的公司移到另一個租戶。請先刪除授權。無法讀取總公司的資料庫時，變更同樣會被拒絕。總公司本身要移到另一個租戶，
必須先讓原租戶改用別的總公司或沒有總公司。

**停用總公司**會結束它的帳號在其他公司的 session，重新啟用之前也不再讓這些帳號進入。其他公司自己的帳號不受影響。

總公司可以讓它的帳號進入其他公司（見[權限與授權指南](../security/permission-authorization.md#讓總公司的帳號進入其他公司)）。
集團的公司可以共用一個公司資料庫、各有自己的資料庫，或兩者混用。下圖是各種情況的帳號存放位置，並列出不屬於集團的公司作為對照；
如何選擇與設定見[部署情境](../guides/deployment-scenarios.md)。

![四種情境。集團共用一個公司資料庫時，總公司的帳號與授權紀錄都在該資料庫，使用者可進入公司 a 與 b。集團的公司各有資料庫時，帳號與授權在總公司的資料庫，a 與 b 的資料庫存放不含密碼的副本。單一公司使用專屬資料庫時，有自己的帳號，沒有授權紀錄。互不相關的公司共用資料庫時，各有自己的帳號，也看不到對方的帳號。](../guides/images/deployment-scenarios.svg)

| 資料 | 存放位置 |
|------|----------|
| 總公司的帳號、密碼與授權（`st_user`、`st_user_access`） | 只在總公司的資料庫 |
| 帳號在某家公司的角色與員工資料 | 那家公司的資料庫 |
| 帳號的登入代號、姓名與啟用狀態的副本（`is_projection` 為真的 `st_user`） | 其他資料庫中，有帳號可進入之公司者 |

副本讓公司的資料可以在自己的資料庫內關聯到人員姓名。它不含密碼，登入、授權與角色的判斷都不會讀取它。讓帳號進入公司、總公司修改帳號，
以及帳號每次在那裡登入時，都會寫入副本。刪除授權後副本仍保留，因為既有資料還會用到這個人的姓名。修改帳號或登入之後若無法寫入副本，
主機會記錄錯誤並繼續執行，受影響的只有顯示的姓名。公司搬到另一個資料庫，或資料庫從備份還原之後，
請以 [`db rebuild-group-accounts`](#7-初始化新部署) 重新寫入副本；它不會刪除任何副本。

原本與總公司共用資料庫的公司，若搬到以該資料庫的複本建立的新資料庫，會連同總公司的帳號與密碼一起帶過去，此時指令會拒絕覆寫。
請先把它們改為副本，**而且只在新資料庫執行**：`st_user` 中 `sys_company_id` 為總公司的每一筆，將 `is_projection` 設為真、
`password` 設為空字串。

總公司的資料庫無法使用時，各公司自己的帳號仍可登入；由總公司授權進入的帳號無法登入：呼叫端得到的回應與密碼錯誤相同，
原因記在主機的記錄。在資料庫恢復之前，需要這些帳號的操作也會失敗：新增帳號（無法檢查登入代號）、員工表單的帳號查詢視窗，
以及開啟列有這類帳號的角色。
把總公司移到另一個資料庫時，必須一併搬移它在 `st_user` 與 `st_user_access` 的資料。

前端讀取 `CompanyInfo.IsInGroup` 與 `CompanyInfo.IsHeadCompany`（登入後取得），以及 `SysInfo.IsMultiTenant`（由
`SystemApiConnector.InitializeAsync` 取得伺服器設定後才有值）。它們只決定畫面顯示什麼；伺服端不會採信這些值，每次檢查時都從 common
資料庫讀取租戶與它的總公司。

設計理由見 [ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md) 決策 2、5、6。

---

## 6. 檔案位置與範例

### 6.1 檔案路徑

以檔案存放的設定位於 `PathOptions.DefinePath` 根目錄。設定存放在 common 資料庫時，兩者則是 `st_define` 的資料列（§4.1）。

| 設定 | 檔案路徑 | 路徑解析 |
|------|---------|---------|
| DatabaseSettings | `<DefinePath>/DatabaseSettings.xml` | `PathOptions.GetDatabaseSettingsFilePath()` |
| DbCategorySettings | `<DefinePath>/DbCategorySettings.xml` | `PathOptions.GetDbCategorySettingsFilePath()` |

### 6.2 DatabaseSettings.xml 範例

```xml
<?xml version="1.0" encoding="utf-8"?>
<DatabaseSettings xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                  xmlns:xsd="http://www.w3.org/2001/XMLSchema">
  <Servers>
    <DatabaseServer Id="sql_main" DisplayName="主要 SQL Server"
                    DatabaseType="SQLServer"
                    ConnectionString="Server=sql.example;Database={@DbName};User ID={@UserId};Password={@Password};" />
  </Servers>
  <Items>
    <!-- common 分類：單一實體載體，Id 與 CategoryId 同名 -->
    <DatabaseItem Id="common" CategoryId="common" DisplayName="共用資料庫"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="erp_common" UserId="erp_user"
                  Password="enc:base64encodeddata..." />

    <!-- company 分類：多租戶切分，每家公司一筆 -->
    <DatabaseItem Id="company001" CategoryId="company" DisplayName="01 公司資料庫"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="company001" UserId="erp_user"
                  Password="enc:base64encodeddata..." />
    <DatabaseItem Id="company002" CategoryId="company" DisplayName="02 公司資料庫"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="company002" UserId="erp_user"
                  Password="enc:base64encodeddata..." />

    <!-- log 分類：框架的 st_log_* 表經由 Id="log" 寫入 -->
    <DatabaseItem Id="log" CategoryId="log" DisplayName="記錄資料庫"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="erp_log" UserId="erp_user"
                  Password="enc:base64encodeddata..." />

    <!-- log 分類：選用的按年項目，給應用程式自有的 log 表使用 -->
    <DatabaseItem Id="log2026" CategoryId="log" DisplayName="2026 應用程式記錄資料庫"
                  DatabaseType="SQLServer" ServerId="sql_main"
                  DbName="log2026" UserId="erp_user"
                  Password="enc:base64encodeddata..." />
  </Items>
</DatabaseSettings>
```

### 6.3 DbCategorySettings.xml

以框架隨附的 [`src/Polhem.Definition/Defaults/DbCategorySettings.xml`](../../../src/Polhem.Definition/Defaults/DbCategorySettings.xml) 為起點，它已將每張框架表登錄在所屬分類下，再加上你自己的表。結構如下，框架的項目以 `...` 省略：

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
        <!-- 你的業務表 -->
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

## 7. 初始化新部署

以 `AddPolhemFramework` 建立的主機，可以用三個指令把空白的資料庫伺服器帶到能登入的狀態。主機在建好 service
provider 之後，透過 `Polhem.Hosting` 的 `DatabaseCommandLine` 執行它們：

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

沒有應用程式專案時，dotnet tool [Polhem.DbManager](../../../tools/DbManager/README.zh-TW.md) 以所有支援資料庫的驅動，
對定義資料夾執行相同的指令：`polhem-db upgrade --define ./Define`。

程式中也可以透過 `IDatabaseInitializer` 使用相同的操作。每個指令都可以重複執行：已存在的東西維持原狀。

| 指令 | 作用 |
|------|------|
| `db create` | 對每個 `DatabaseItem`，連線字串所指的資料庫不存在時建立它。 |
| `db check` | 逐一連線每個 `DatabaseItem`，回報 `ok` 或資料庫引擎的錯誤。不會建立任何東西；只有 SQLite 在連線字串允許時會建立空白檔案。 |
| `db upgrade [--dry-run] [--allow-narrowing] [--full-compare] [--table <名稱>]...` | 對 `DbCategorySettings` 的每個分類，在每個 `CategoryId` 為該分類的 `DatabaseItem` 中建立或升級每張表。`--table` 只處理指定的資料表，可重複；沒有任何分類登記的名稱會被列出，指令以失敗結束。`--dry-run` 只列出陳述式、不執行；`--allow-narrowing` 允許縮短欄位的變更。`st_table_upgrade` 的升級紀錄顯示已是目前定義的資料表，不再和資料庫比對；`--full-compare` 會比對每一張表，找得出手動對資料表做的變更。依紀錄判定沒有變更的表，該行顯示 `unchanged (upgrade record)`；上一次升級失敗或沒有完成時，該行也會註明。 |
| `db add-company-column [--dry-run]` | 對登記在 `company` 分類下、缺少 `sys_company_id` 的每個 table schema，加上這一欄與以它為首欄的唯一索引，並存回定義。`--dry-run` 只列出、不存檔。之後執行 `db upgrade` 套用到資料庫。 |
| `db seed-admin --company <id> [選項]` | 在 common 資料庫建立一家公司，在該公司的資料庫建立它的第一位使用者，並在該公司給這位使用者 `Administrator` 角色。公司代號最多 10 個 ASCII 英文字母或數字，一律以小寫儲存（`ACME` 會存成 `acme`）；登入該公司時大小寫皆可。選項：`--user`（預設 `admin`）、`--name`、`--company-name`、`--company-database`、`--currency`（預設 `USD`）、`--no-admin-role`、`--head-company`（讓公司成為所屬租戶的總公司），以及 `IsMultiTenant` 時使用的 `--tenant`（新公司必填；租戶不存在時會建立）與 `--tenant-name`。見 [§5.6](#56-租戶與公司集團)。 |
| `db rebuild-group-accounts` | 對每個是[公司集團](#56-租戶與公司集團)的租戶，重新寫入其他公司資料庫裡總公司帳號的副本，並列出每家公司寫入的筆數。與總公司共用資料庫的公司會略過。已停用的公司也包含在內。某家公司失敗時，其他公司仍會繼續，指令最後以失敗結束。沒有任何租戶有總公司，或某家總公司已停用時，指令也會失敗。 |
| `db operator add --id <id> [--name <name>]`、`db operator disable --id <id>`、`db operator reset --id <id>` | 管理 common 資料表 `st_operator` 中的部署維運帳號；這類帳號在維運登入頁登入，不屬於任何公司（[權限與授權指南第三部分](../security/permission-authorization.md)）。`add` 建立帳號，`disable` 停用帳號並結束它的 session，`reset` 設定新密碼、結束它的 session、移除連結的外部身分並重新啟用帳號。帳號最多 20 個字元。 |
| `db operator identities --id <id>`、`db operator unlink --id <id>` | `identities` 列出連結到維運帳號的外部身分；`unlink` 移除全部連結並結束該帳號的 session。帳號的密碼不變（[維運人員的外部登入](../security/permission-authorization.md#維運人員的外部登入)）。 |

**各引擎的 `db create`。** 連線字串中的登入帳號需要建立資料庫的權限；沒有的話，請 DBA 建好資料庫後直接執行
`db upgrade`。

| 引擎 | 行為 |
|------|------|
| SQL Server、PostgreSQL、MySQL | 連到引擎的管理資料庫，建立指定名稱的資料庫。資料庫名稱無法以參數傳遞，因此名稱只能包含 ASCII 英文字母、數字與底線，最長 63 個字元。 |
| SQLite | 建立資料庫檔案與所在目錄。記憶體資料庫沒有東西要建立。 |
| Oracle | 不建立任何東西：schema 由 DBA 建立。 |

**SQL Server：`READ_COMMITTED_SNAPSHOT`。** 建議部署的每個資料庫都開啟。SQL Server 預設會鎖住查詢讀取的資料，所以清單會等待
進行中的存檔，少數情況下其中一方會因死結而失敗。開啟後，查詢改讀最後一次 commit 的版本，與 PostgreSQL、MySQL、Oracle 相同。
`db create` 會為它建立的資料庫開啟。資料庫若已存在（由較早的版本或 DBA 建立），請在沒有人使用時執行下列指令，
因為它會中止進行中的交易；資料列的舊版本存放在 `tempdb`：

```sql
ALTER DATABASE [company] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
```

**`db upgrade`** 需要每個有資料表的分類都有對應的 `DatabaseItem`。`CategoryId` 空白的資料庫項目，視為屬於其
`Id` 所指的分類。

資料表升級之後，`db upgrade` 會為每家沒有租戶的公司補上租戶（[§5.6](#56-租戶與公司集團)），並逐一輸出。使用 `--table` 時，只有指名的
資料表包含 `st_company` 或 `st_tenant` 才會執行。

`db upgrade` 在變更任何東西之前，會先檢查部署是否已準備好讓多家公司共用資料庫（§5.5）；沒準備好時就停下，並列出要修正的項目：

- `company` 分類下沒有 `sys_company_id` 的 table schema，例如由舊版產生的。`db add-company-column` 會補上。
- `st_company` 中不是「最多 10 個小寫 ASCII 英文字母或數字」的公司代號。不會自動改寫：重新命名公司會牽動所有存放該代號的地方。

檢查通過後，`st_company.sys_id` 收窄為公司代號的寬度時不需要 `--allow-narrowing`。資料表升級完成後，company 表中沒有
`sys_company_id` 的資料列，會指派給 `company_database_id` 指向其資料庫的那家公司，並輸出筆數。有多家公司指向該資料庫時，
這些資料列會列為問題，留給你自行指派；沒有任何公司指向的資料庫則不處理。

**`db operator`** 的 `add` 與 `reset` 從環境變數 `POLHEM_OPERATOR_PASSWORD` 讀取密碼，或以不回顯的提示輸入；沒有對應的
命令列選項。這些指令自行建立 business object、不經過 API，所以不需要 session，也不經過網路：能執行主機的人就能建立維運帳號。
新部署以 `add` 建立第一個維運帳號，該維運人員再登入並發行第一把 API 金鑰（[API 金鑰管理](../security/api-key-management.md)）。

**`db seed-admin`** 不會變更任何已存在的資料列，尤其不會取代既有使用者的密碼。密碼從環境變數
`POLHEM_ADMIN_PASSWORD` 讀取，或以不回顯的提示輸入；沒有對應的命令列選項。`company` 分類恰有一個 `DatabaseItem`
時，可以省略 `--company-database`。使用者屬於該公司，因此以公司代號、自己的帳號與密碼登入。

對表單的每一次呼叫，都需要一個持有該動作的角色（見
[權限與授權指南 §3](../security/permission-authorization.md#3-授權角色)），所以這個指令也會在公司的資料庫建立
`Administrator` 角色、指派給這位使用者，並授予它每個權限模型的每個動作，記錄範圍一律為 `All`。這些模型是
`ProgramSettings.xml` 與 `PermissionModels.xml` 組合出來的模型，也包含沒有任何模型認領的表單。登記更多表單之後再執行
一次這個指令：它只補上新表單需要的授權，其餘都不變，因此你縮小過範圍的授權會維持原狀。公司自己存在資料庫裡的模型不會讀取。
`--no-admin-role` 則完全不處理角色。

有維運帳號可以登入之後，也可以在維運主控台新增其他公司，它會建立相同的管理員與角色。主控台新增的公司幣別為 `USD`；
要用其他幣別請執行 `db seed-admin --currency`。主控台正在新增公司時，不要執行 `db seed-admin`。伺服器在新增過程中
停止時，公司會維持停用：請對它執行 `db seed-admin`，再到主控台啟用。

結束碼：成功為 `0`，有項目失敗為 `1`，無法解讀命令列為 `2`。
`db create` 與 `db upgrade` 不會等待輸入；`db upgrade` 每處理完一張表就輸出一行，最後一行是摘要，因此其他程式可以
執行它們並即時顯示輸出。`db seed-admin` 只有在沒有設定 `POLHEM_ADMIN_PASSWORD` 時才會等待輸入，`db operator add` 與 `reset` 只有在沒有設定
`POLHEM_OPERATOR_PASSWORD` 時才會等待輸入。DefineEditor 就是這樣透過
Polhem.DbManager 執行 `db check` 與 `db upgrade`（見[它的 README](../../../tools/DefineEditor/README.zh-TW.md#資料庫相關工作)）。

---

## 相關文件

- [架構總覽](../architecture/architecture-overview.md) — Definition-Driven 架構全貌
- [開發指引](../guides/development-cookbook.md) — 框架初始化順序與開發流程
- [資料庫命名規範](database-naming-conventions.md) — 表名 / 欄位命名規則
- [ADR-005：FormSchema 定義驅動架構](../../../maintainers/adr/adr-005-formschema-driven.md)
- [ADR-010：邏輯資料庫分類設計](../../../maintainers/adr/adr-010-logical-database-category.md) — 為何引入 DbCategory 抽象層
