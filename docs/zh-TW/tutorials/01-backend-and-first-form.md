<!-- source: en/tutorials/01-backend-and-first-form.md blob: d7939e2482769eb5e2c4a3e2326e0d4cea4001d5 -->
# 後端與第一個表單：類別

[English](../../en/tutorials/01-backend-and-first-form.md)

約 45 分鐘 · 完整程式碼：[`samples/Tutorial/Step01`](../../../samples/Tutorial/Step01/)

> 建立承載 Polhem 後端的網站，給它一個 SQLite 資料庫，再以三個定義檔加上第一個表單 `Category`。最後你會登入、在瀏覽器輸入類別，並透過 JSON-RPC 讀回來。

本章分兩半。前半一次設定好主機：套件、`Program.cs`、Blazor 外殼與資料庫。後半加一個表單，之後每一章都重複這件事。

## 1. 建立專案

建立一個空的 ASP.NET Core 專案並加入套件：

```bash
dotnet new web -o Northwind
cd Northwind
dotnet add package Polhem.Hosting
dotnet add package Polhem.Web.Blazor.Server
dotnet add package Polhem.Web.Blazor.Mud
dotnet add package Polhem.JsonRpc.AspNetCore --version 1.4.0
dotnet add package Microsoft.Data.Sqlite
```

| 套件 | 帶來什麼 |
|------|----------|
| `Polhem.Hosting` | 後端：定義、資料存取、商業物件、工作階段，以及資料庫指令 |
| `Polhem.Web.Blazor.Server` | 讓 Blazor 前端在同一個行程裡呼叫後端 |
| `Polhem.Web.Blazor.Mud` | 以 MudBlazor 繪製的畫面：登入、選單、清單、表單、查詢挑選 |
| `Polhem.JsonRpc.AspNetCore` | JSON-RPC 端點，給這個行程以外的用戶端。Polhem 套件指定了它的確切版本，請用那一版 |
| `Microsoft.Data.Sqlite` | SQLite 驅動程式。框架不附驅動程式，由你加入所用資料庫的那一個 |

`samples/Tutorial/Step01` 的專案參考的是 repo 裡的 Polhem 專案而不是套件，所以它會以它所說明的原始碼建置。其餘內容都和你在這裡寫的一樣。

固定連接埠，讓本教學裡的網址相符。取代 `Properties/launchSettings.json`：

[launchSettings.json](../../../samples/Tutorial/Step01/Properties/launchSettings.json "snippet")

## 2. 撰寫 `Program.cs`

取代 `Program.cs`：

[Program.cs](../../../samples/Tutorial/Step01/Program.cs "snippet")

- **驅動程式。** `DbProviderRegistry` 與 `DbDialectRegistry` 告訴框架如何開啟 SQLite 連線、如何寫 SQLite 的 SQL。每種資料庫各有一組；[快速上手](../getting-started/getting-started.md#3-註冊資料庫方言)列出了它們。
- **`AddPolhemBackend`** 就是後端。它讀取專案旁的定義資料夾 `Define`，並註冊框架需要的一切。
- **`AddPolhemBlazor` 搭配 `UseLocalProvider`** 讓頁面直接呼叫後端，不經網路。**`AddPolhemShell`** 加上登入畫面、選單與表單頁面；它指定的公司與使用者只是登入畫面的預設值。**`AddPolhemMud`** 以 MudBlazor 繪製它們。
- **`AddJsonRpcServer` 與 `MapJsonRpc("/api")`** 在 `/api` 公開同一個後端，給任何其他用戶端。第 7 節會呼叫它。
- **`DatabaseCommandLine.TryRun`** 讓 `dotnet run -- db …` 執行資料庫指令後結束，而不是啟動網站。第 4 節會用到。

後端需要一把主金鑰，用來保護設定裡的其他金鑰。開發時它可以是第一次執行時建立的檔案。取代 `appsettings.Development.json`：

[appsettings.Development.json](../../../samples/Tutorial/Step01/appsettings.Development.json "snippet")

在 Development 以外的環境，網站改從 `POLHEM_MASTER_KEY` 環境變數讀取金鑰。不要把 `Define/Master.key` 放進版本控制。

## 3. 加上 Blazor 外殼

頁面來自套件，網站只需要 Blazor 的進入點。在 `Components/` 下建立這些檔案：

[Components/App.razor](../../../samples/Tutorial/Step01/Components/App.razor "snippet")

[Components/Routes.razor](../../../samples/Tutorial/Step01/Components/Routes.razor "snippet")

[Components/_Imports.razor](../../../samples/Tutorial/Step01/Components/_Imports.razor "snippet")

[Components/Pages/Home.razor](../../../samples/Tutorial/Step01/Components/Pages/Home.razor "snippet")

[Components/Pages/FormHost.razor](../../../samples/Tutorial/Step01/Components/Pages/FormHost.razor "snippet")

`PolhemShellLayout` 在你登入前顯示登入畫面，登入後顯示選單。一個頁面 `FormHost` 顯示所有表單：路由指定表單，`FormPage` 依它的定義建出清單與編輯畫面。

## 4. 建立資料庫

框架從 `Define` 資料夾裡的 XML 檔讀取設定。其中一個由你自己寫：資料庫在哪裡。建立 `Define/DatabaseSettings.xml`：

[Define/DatabaseSettings.xml](../../../samples/Tutorial/Step01/Define/DatabaseSettings.xml "snippet")

框架把資料分到三種資料庫類別：`common` 放工作階段與公司，`company` 放帳號與業務資料，`log` 放稽核紀錄。正式部署常讓它們各用一個資料庫；這裡三者放在同一個 SQLite 檔。`|DataDirectory|` 代表存放 `Define` 的資料夾，也就是專案資料夾，不論你從哪個資料夾啟動網站。

接著建立資料表：

```bash
dotnet run -- db upgrade
```

後端第一次執行時，會補上 `Define` 還沒有的框架預設定義：`SystemSettings.xml`、`DbCategorySettings.xml`、每個框架資料表的 `TableSchema`，以及框架自己的幾個表單。它不會覆寫已存在的檔案，所以這些檔案歸你修改。接著指令建立 `DbCategorySettings.xml` 列出的每個資料表，每個資料表印一行。

建立第一個使用者，以及它所在的公司：

```bash
dotnet run -- db seed-admin --company northwind --company-name "Northwind Traders"
```

指令會詢問使用者 `admin` 的密碼，或從 `POLHEM_ADMIN_PASSWORD` 環境變數讀取。記住它：第 6 節要用它登入。指令也會給
`admin` 一個 `Administrator` 角色，持有後端所知每張表單的每個動作。使用者只能透過角色使用表單，所以每次新增表單後都要再執行一次
這個指令，第 5 節就會這麼做。

和主金鑰一樣，不要把 `northwind.db` 放進版本控制。

## 5. 加上第一個表單

一個表單是三個定義檔，都以表單命名：

| 檔案 | 描述 |
|------|------|
| `FormSchema` | 表單的欄位，以及清單與查詢挑選如何顯示它 |
| `TableSchema` | 背後的資料表：欄位、型別、索引 |
| `FormLayout` | 編輯畫面如何排列欄位 |

### 表單結構

建立 `Define/FormSchema/Category.FormSchema.xml`：

[Define/FormSchema/Category.FormSchema.xml](../../../samples/Tutorial/Step01/Define/FormSchema/Category.FormSchema.xml "snippet")

- `ProgId` 是表單的名稱。選單、API 與其他檔案都用它來指稱表單。
- `CategoryId="company"` 把資料放進公司資料庫。業務資料一律放這裡；每家公司只看得到自己的資料列。
- `ListFields` 是清單的欄位，`LookupFields` 是其他表單查詢挑選類別時顯示的欄位（第 2 章）。
- `FormTable` 把表單對應到資料表 `ft_category`。`ft_` 前綴代表應用程式的資料表；框架自己的資料表以 `st_` 開頭。
- 以 `sys_` 開頭的欄位依循框架慣例：`sys_no` 是資料表的序號，`sys_rowid` 是資料列的識別，`sys_id` 是代碼，`sys_name` 是名稱。會被其他表單查詢挑選的表單需要 `sys_id` 與 `sys_name`。

### 資料表結構

建立 `Define/TableSchema/company/ft_category.TableSchema.xml`。資料夾名稱就是資料庫類別：

[Define/TableSchema/company/ft_category.TableSchema.xml](../../../samples/Tutorial/Step01/Define/TableSchema/company/ft_category.TableSchema.xml "snippet")

資料表比表單多一個欄位：`sys_company_id`，資料列所屬的公司。框架會填入它、也依它篩選，所以表單從不顯示它。`sys_company_id` 加 `sys_id` 的唯一索引讓每家公司可以使用相同的代碼。索引名稱裡的 `{0}` 代表資料表名稱。

在第一次執行寫出的 `Define/DbCategorySettings.xml` 登記資料表。在 `company` 類別的 `Tables` 加上這一行：

[Define/DbCategorySettings.xml](../../../samples/Tutorial/Step01/Define/DbCategorySettings.xml#company-tables "snippet")

### 版面

建立 `Define/FormLayout/Category.FormLayout.xml`：

[Define/FormLayout/Category.FormLayout.xml](../../../samples/Tutorial/Step01/Define/FormLayout/Category.FormLayout.xml "snippet")

版面由區段組成，區段依編輯畫面顯示的順序列出它的欄位。版面沒有列出的欄位（例如 `sys_rowid`）仍屬於表單，只是不顯示。

### 登記表單

後端只提供 `Define/ProgramSettings.xml` 登記的表單，這個檔案由第一次執行寫入。在它的 `Items` 加入這一行：

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step01/Define/ProgramSettings.xml#programs "snippet")

`Actions` 列出表單提供的動作：這裡是新增、讀取、更新與刪除記錄。要求其他動作的呼叫會被拒絕，呼叫檔案沒有列出的表單也一律拒絕。
網站第一次啟動時，也會把框架自己的項目（`System`、`AuditLog`、`AuditRule`、`PermissionModel`、`Role`、`User`）加進這個檔案，並在改寫時拿掉檔案的註解。

### 選單

建立 `Define/MenuSettings.xml`，讓表單出現在選單裡：

[Define/MenuSettings.xml](../../../samples/Tutorial/Step01/Define/MenuSettings.xml "snippet")

建立新的資料表：

```bash
dotnet run -- db upgrade
```

只會建立 `company.ft_category`；其他資料表已經存在。接著讓 `Administrator` 角色可以使用新表單：

```bash
dotnet run -- db seed-admin --company northwind
```

使用者、公司與角色都已存在，所以指令不會變更它們，只會為 `Category` 補上角色的授權。它仍會詢問密碼，但不會套用到既有使用者。

## 6. 執行網站

```bash
dotnet run
```

開啟 <http://localhost:5180>。以 `admin` 和第 4 節的密碼登入公司 `northwind`。選單出現 **Categories**。選 **New**，輸入代碼與名稱後儲存：清單出現新的類別。編輯它、刪除它、依欄位篩選清單。這些都不是你寫的程式。

## 7. 透過 JSON-RPC 呼叫同一個表單

網站也在 `/api` 提供後端。這個指令稿登入公司並列出類別，和畫面做的是同樣的呼叫：

[call-api.sh](../../../samples/Tutorial/Step01/call-api.sh "snippet")

在網站執行時，從專案資料夾執行它：

```bash
POLHEM_ADMIN_PASSWORD='<你的密碼>' ./call-api.sh
```

它把每個類別印成一個 JSON 物件，內容是 `ListFields` 的欄位。

每個呼叫都帶 `X-Api-Key` 標頭。在部署發出第一把 API 金鑰之前，任何非空值都能通過；發行金鑰請見 [API 金鑰管理](../security/api-key-management.md)。這裡的呼叫以純 JSON 傳送引數；格式與加密的寫法見 [JSON-RPC 前端整合指引](../api/jsonrpc-frontend-integration.md)。

## 你完成了什麼

一個會讓使用者登入、在瀏覽器與 JSON-RPC 上提供一個表單的網站，資料在一個資料庫裡。這個表單是三個 XML 檔加三行設定。

下一章加入彼此參照的表單：產品挑選它的供應商與類別。
