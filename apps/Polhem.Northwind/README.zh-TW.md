# Polhem.Northwind

[English](README.md) | **繁體中文**

一個示範範例 —— 經典的 **Northwind** 進銷存業務案例 —— 建構於 [Polhem](../../README.zh-TW.md) 框架之上，展示如何以定義組裝出一套應用。它存在的目的，是把一個論點變得具體：

> **一張具備完整新增／查詢／修改／刪除、清單瀏覽、跨表 lookup 的畫面，就是幾個 XML 定義檔 —— 不是 UI 程式、不是 CRUD 程式、不是 SQL。**

主檔表單、含三個 lookup 的 master-detail 訂單、框架組織表、逐張表單的稽核規則維護，以及恰好一個手寫的業務物件（訂單規則）—— 其餘全是定義。

## 展示了什麼

- **定義驅動的 CRUD** —— `FormSchema` 是唯一真實來源，同時驅動 UI 表單、清單檢視、資料庫表與驗證面。
- **零程式碼的跨表 lookup** —— XML 裡一個關連欄位加上欄位對應，就得到挑選對話框、外鍵、以及反正規化的顯示欄（重載時由 server JOIN 重算）。
- **Master-detail 單據** —— 訂單帶一個明細表格，每列可挑選商品，整筆一次儲存、一次重載。
- **宣告式規則，其餘交給一個業務邏輯物件** —— 訂單的必填欄位、至少一筆明細的檢查、每列金額與訂單總額宣告在它的 `FormSchema`；單據編號、狀態轉移、建立者與庫存警告是全應用**唯一**的 C# 業務邏輯，集中在一個 `OrderBO`。下方對照表精確標示哪些行為屬定義、哪些屬框架、哪些屬應用程式碼。
- **框架系統表（`st_`）與業務表（`ft_`）並存** —— `Employee` / `Department` 是應用沿用並擴充的框架表；`Customer` / `Product` / `Order` 是應用自定義的業務表。
- **在地化標題與租戶客製層** —— 訂單表單的 zh-TW 標題來自語系資源，客製層再改掉其中兩個、其餘照樣繼承。兩者都是定義檔，都不是程式碼。
- **欄位異動時詢問伺服器** —— 在訂單明細挑選商品時會呼叫訂單的業務物件（`ValueChangeCallback`），帶回商品目前的單價，這個欄位查詢視窗並不顯示；修改數量時，超過庫存會出現警告。
- **公司集團** —— `northwind` 是總公司，讓它的兩個帳號進入子公司 `nwasia`；子公司共用公司資料庫，但有自己的資料。
- **誰建立了訂單** —— 訂單清單與表單顯示建立者的姓名，從帳號關聯而來；建立者由伺服器記錄，用戶端送來的值一律不採用。
- **前端會依循的權限** —— 每張表單都綁定一個同名的權限模型；`demo-ro` 帳號只能讀取，也不能開啟產品與 Administration 下的表單，所以每個 head 都會對它隱藏 New、Save、Delete，並以唯讀開啟資料，而後端照樣會拒絕這些呼叫。
- **開啟關聯資料** —— 在唯讀的訂單上雙擊客戶或明細的產品，會在對話框中以唯讀方式開啟那筆資料。`demo-ro` 不能讀取產品，所以開產品時會看到拒絕訊息，也不會送出任何請求。
- **一個後端、兩個 host** —— 業務物件、Repository 與種子資料放在一個類別庫裡，JSON-RPC server 與 Blazor Server head 都執行它，使用同一份定義與同一個資料庫。

## 線上試用

| 前端 | 網址 |
|------|------|
| Blazor Server，MudBlazor | <https://polhem-northwind.onrender.com/> |
| Blazor WebAssembly，MudBlazor | <https://polhem-northwind.onrender.com/wasm/> |
| Blazor Server，Fluent UI | <https://polhem-northwind.onrender.com/fluent/> |
| Blazor WebAssembly，Fluent UI | <https://polhem-northwind.onrender.com/fluent-wasm/> |
| Avalonia（WebAssembly） | <https://polhem-northwind.onrender.com/web/> |

帳號密碼都是 `demo`（唯讀帳號是 `demo-ro`，密碼一樣是 `demo`）。每個前端的登入畫面都有連結通往其他前端；Blazor head 的登入畫面下方還有一行連到這個 repo。網站放在免費主機上，閒置一段時間後第一次開啟要等大約一分鐘，服務重啟後資料會回到初始狀態。

## 執行 demo

需要 **.NET 10 SDK**。資料庫為 SQLite，首次執行時自動建立並灌入種子 —— 免安裝。

> **示範用的 master key 是公開的。** 未設定 `POLHEM_MASTER_KEY` 時，後端會把它設為 `NorthwindCredentials.DemoMasterKey`，
> 這個值公開在本 repository 裡，讓剛 clone 下來的專案不必設定就能執行；任何人都能用它解開它所保護的內容。以本示範為基礎的
> 部署必須在後端啟動前，透過部署機制設定自己的 `POLHEM_MASTER_KEY`；見
> [ADR-015](../../maintainers/adr/adr-015-master-key-environment-default.md)（英文）。

### 從 VS Code（推薦）

開啟此 repository，在「執行與偵錯」下拉選 **Run Polhem.Northwind (Server + Desktop)**，按 <kbd>F5</kbd>。它會一併建置並啟動 JSON-RPC 後端與桌面前端。

### 從命令列

在 repository 根目錄開兩個終端機：

```bash
# 1. 後端（JSON-RPC，http://localhost:5100）
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Server

# 2. 桌面前端
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Desktop
```

接著在 app 中：**Connect**（endpoint 已預填）→ 以下列任一個種子帳號 **Sign in**：

| 帳號 | 密碼 | 文化 | 看到的是 |
|---|---|---|---|
| `demo` | `demo` | `en-US` | 英文標題與格式 |
| `demo-tw` | `demo` | `zh-TW` | 繁體中文標題（含租戶客製過的那兩個）與格式 |
| `demo-ro` | `demo` | `en-US` | 同一份資料，但全部唯讀（New、Save、Delete 都隱藏），也不能開啟產品與 Administration 下的表單 |
| `asia` | `demo` | `en-US` | 只能進入子公司 `nwasia`；登入時把公司改成 `nwasia` |

前三個帳號屬於總公司 `northwind`（登入畫面已預先填好），在那裡看到同一份資料；子公司的說明見[公司集團](#公司集團)。session 的語言取自帳號（`st_user.culture`），不看作業系統。[Blazor Server](#網頁前端blazor-server) 與 [Blazor WebAssembly](#網頁前端blazor-webassembly) head 是例外：它們的畫面跟隨登入畫面的語言切換。`demo` 與 `demo-tw` 擁有 `OrderClerk` 角色，可對每張表單做任何操作；`demo-ro` 擁有 `OrderViewer`，只能讀取訂單、類別、供應商、客戶、貨運商、部門與員工，其他都不行。權限模型由 `Define/PermissionModels.xml` 宣告；角色、角色的授權與擁有者則在 `Polhem.Northwind.Backend/SeedData/` 的 `Role.json`、`RoleGrant.json`、`UserRole.json`，由種子寫入 `st_role`、`st_role_grant`、`st_user_role`。這三張表每次啟動都會補上缺少的資料列，所以後續版本新增的授權也會寫進既有的 `northwind.db`。每個帳號也各自連到一位員工（`st_employee.user_rowid`）：`demo` 連到 Nancy Davolio、`demo-tw` 連到 Andrew Fuller、`demo-ro` 連到 Janet Leverling，所以在查詢窗格對訂單的業務員選**我**，會列出該帳號自己的訂單。在 `nwasia`，`demo`、`demo-tw` 與 `asia` 擁有 `OrderClerk`，`asia` 連到員工 `A001`。種子只在帳號還沒有連結、而且該員工沒有連到既有使用者時才寫入。

### 網頁前端（Avalonia WASM）

同一套 UI 也能透過 **Avalonia Browser** head 在瀏覽器執行 —— 相同的 `App`、view model、view
編譯成 WebAssembly。需要 `wasm-tools` workload（`sudo dotnet workload install wasm-tools`）與上面
執行中的 server，然後：

```bash
# 網頁前端 dev server（Avalonia WASM，http://localhost:5200）
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Browser
```

開啟 <http://localhost:5200/>，以相同方式連線 / 登入。WASM 專屬接線（localStorage endpoint、
async 連線、overlay 對話框、publish 注意事項）見
[`Polhem.Northwind.Browser/README.md`](Polhem.Northwind.Browser/README.zh-TW.md)。

### 網頁前端（Blazor Server）

**`Polhem.Northwind.Blazor`** 以 `Polhem.Web.Blazor.Server` 宿主上的 `Polhem.Web.Blazor.Mud` 呈現同一批表單：瀏覽器裡是 MudBlazor，元件在伺服器上執行。
它在自己的行程裡執行 `Polhem.Northwind.Backend` 的後端，不需要另外啟動 server：

```bash
# Blazor Server head（http://localhost:5300）
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Blazor
```

開啟 <http://localhost:5300/>，選好語言，再以上面任一個帳號登入。與 Avalonia head 不同的地方：

- **後端在同一個行程**（`UseLocalProvider`），使用與 `Polhem.Northwind.Server` 相同的 `Define/` 與 `northwind.db`，
  所以在這裡儲存的訂單，桌面 head 也看得到。Local 呼叫會略過 API 金鑰與保護等級的檢查，適合使用者都受信任的網站；
  登入的要求與上述的表單權限仍然適用。若要改經 JSON-RPC 呼叫執行中的 `Polhem.Northwind.Server`，先啟動它，再以
  `--Northwind:Mode=Remote` 執行這個 head；endpoint 與 API 金鑰在 `appsettings.json`。
- **語言在登入前選擇，不取自帳號。** Blazor Server 的連線會一直沿用開始時的文化，而登入狀態就存在這條連線裡，
  要套用帳號的文化就得重新載入頁面，也就登出了。因此登入畫面的切換會趁還沒有人登入時，把語言存進 cookie 並重新載入頁面；
  還沒切換過時，由瀏覽器的語言決定。之後每個帳號看到的都是切換所顯示的語言：以英文登入的 `demo-tw` 看到英文畫面，
  只有使用者名稱因為是資料而顯示中文；以繁體中文登入的 `demo` 則看到繁體中文畫面。
- **登入狀態存在瀏覽器分頁的連線裡。** 重新載入頁面或開新分頁都要重新登入。
- 殼層（登入、由 `MenuSettings.xml` 產生的選單、所有表單共用的一個路由頁面）是這個 head 自己的程式碼；表單則是框架的 `FormPage`。

### 網頁前端（Blazor Server，Fluent UI）

**`Polhem.Northwind.BlazorFluent`** 以 [`Polhem.Web.Blazor.Fluent`](../../src/Polhem.Web.Blazor.Fluent/README.zh-TW.md) 呈現相同的表單。
它是 Razor 類別庫，不是獨立的網站：上面的 Blazor Server head 把它掛在 `/fluent/`，作為同一個行程裡的第二個 Blazor app，
兩者共用後端、登入設定與語言 cookie。執行那個 head 後開 <http://localhost:5300/fluent/>。

### 網頁前端（Blazor WebAssembly）

**`Polhem.Northwind.BlazorWasm`** 以 `Polhem.Web.Blazor.Wasm` 宿主上的同一個 `Polhem.Web.Blazor.Mud` 套件呈現同一批表單：
元件在瀏覽器中執行，透過 JSON-RPC 呼叫 `Polhem.Northwind.Server`。需要先啟動上面的 server：

```bash
# Blazor WebAssembly head（http://localhost:5600）
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.BlazorWasm

# Fluent UI 版的同一個 head（http://localhost:5700）
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.BlazorFluentWasm
```

端點與 API key 在 `wwwroot/appsettings*.json`；端點留空代表頁面同一來源的 `/api`。server 的開發用 CORS 政策允許這個 port 呼叫它。
登入行為與 Blazor Server head 相同：語言在登入畫面選擇，重新整理會登出。這個宿主的需求與不能呼叫的方法，見
[`Polhem.Web.Blazor.Wasm`](../../src/Polhem.Web.Blazor.Wasm/README.zh-TW.md)。

### 所有網頁前端放在同一個網站（Demo 環境）

以 `Demo` 環境執行 Blazor head 時，它還會在 `/api` 提供 JSON-RPC 端點，並提供三個發佈好的 WASM bundle，全部在同一個行程、
同一個來源。各前端放在哪個路徑，見 [`Shared/NorthwindDemoSite.cs`](Shared/NorthwindDemoSite.cs)，這個檔案連結進網站上的每個 head。公開 demo 網站就是這個形態：WASM head 呼叫
`/api` 不需要 CORS 政策，所有前端讀同一個 `northwind.db`，在一邊存的資料其他前端看得到。

```bash
# 1. 先發佈 WASM head（需要 wasm-tools workload）
dotnet publish apps/Polhem.Northwind/Polhem.Northwind.Browser -c Release -o artifacts/northwind-browser
dotnet publish apps/Polhem.Northwind/Polhem.Northwind.BlazorWasm -c Release -o artifacts/northwind-blazor-wasm
dotnet publish apps/Polhem.Northwind/Polhem.Northwind.BlazorFluentWasm -c Release -o artifacts/northwind-fluent-wasm

# 2. 以 Demo 環境執行 Blazor head（http://localhost:5400）
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Blazor --launch-profile Demo
```

開 <http://localhost:5400/>；每個前端的登入畫面都有連結通往另外四個，而且只在這個網站上出現。Avalonia head 會在新分頁開啟，
因為它的殼層一律透過瀏覽器的 launcher 開連結；它在 `/web/` 底下提供時，會預填同源的 `/api` 端點。
`Northwind:BrowserBundle`、`Northwind:BlazorWasmBundle` 與 `Northwind:FluentWasmBundle` 指定 bundle 資料夾（各發佈輸出的
`wwwroot`）；`Demo` launch profile 已指向上面指令的輸出，任一資料夾裡沒有 `index.html` 時 host 會拒絕啟動。

因為所有帳號的密碼都是公開的，Demo 環境也照公開網站的方式運作：登入失敗不會鎖住帳號、錯誤回應只帶固定訊息而不帶例外內容、`/api` 與 Blazor 連線的建立（兩個 Blazor Server head 都算）依用戶端位址限速（位址取自
主機前方 Cloudflare 節點的 `CF-Connecting-IP` 標頭），`/api` 不接受批次請求與超過 1 MB 的內容。維運人員管理的是整個安裝，所以部署裡只要有任何維運帳號（`db operator add`），主機就拒絕啟動。細節在 `Demo/NorthwindDemo.cs`。

訪客不能在那裡變更共用帳號，以及這些帳號所依賴的設定，不論變更來自前端還是直接呼叫 `/api`：`demo`、`demo-tw`、`demo-ro` 與 `asia`
帳號不能編輯或停用，密碼不能變更或重設，能否進入 `nwasia` 也不能變更；種子角色不能變更或刪除；其他角色不能列入種子帳號；權限模型只能檢視。
回應的訊息會說明原因。訪客自己新增的帳號與角色照常運作，所以每個帳號指令都能拿它們來試。細節在
`Demo/SharedAccounts.cs`；開發用的主機沒有這些限制。

同一個網站也能以單一容器執行，在 repo 根目錄用 [`Dockerfile`](Dockerfile) 建置。資料庫放在容器裡、啟動時灌種子，
所以每個新容器都從種子資料重新開始：

```bash
docker build -f apps/Polhem.Northwind/Dockerfile -t polhem-northwind-demo .
docker run --rm -p 8080:8080 polhem-northwind-demo    # http://localhost:8080/ 與上面其他路徑
```

### 行動前端（Avalonia iOS / Android）

同一套 UI 也能以 Avalonia single-view head 在 iOS 與 Android 上執行，並連同上面執行中的 server。
下方預設用 **Debug** 跑（免簽章、迭代快）。Release 建置維持 SDK 預設的 partial trim，這是 Polhem
支援的配置：`Polhem.Definition` 隨套件附上 `ILLink.Descriptors.xml`，保留 `XmlSerializer` 以反射
存取的定義型別。不支援 full trim 與 NativeAOT，設定成那樣的建置會收到 `POLHEM9004` 警告。
iOS 上實機則另需 Apple Developer 簽章憑證。畫面會響應式重排 —— 窄螢幕下表單
單欄、清單卡片化 —— 且 Android 硬體 / 手勢返回鍵會先退記錄 → 關分頁，才退出 app。

```bash
# iOS 模擬器（需 ios workload + Xcode；先啟動一個模擬器）
dotnet build apps/Polhem.Northwind/Polhem.Northwind.iOS -t:Run -f net10.0-ios -c Debug

# Android 模擬器（需 Android SDK + JDK 17；先啟動一個 AVD）
dotnet build apps/Polhem.Northwind/Polhem.Northwind.Android -t:Run -f net10.0-android -c Debug
```

在 **Android 模擬器**，主機要用 `10.0.2.2`（非 `localhost`），endpoint 填 `http://10.0.2.2:5100/api`；
manifest 已開 dev 明文 HTTP。在 **iOS 模擬器**則用 `http://localhost:5100/api`（ATS 於 dev 允許任意連線）。

> 任一個 host 首次執行時，會在 `Define/` 旁（`apps/Polhem.Northwind/northwind.db`，已被 `.gitignore` 涵蓋）建立 `northwind.db` 並灌入 Northwind 子集，資料量足以讓清單分成好幾頁。資料取自 Microsoft 的 [sql-server-samples](https://github.com/microsoft/sql-server-samples)（MIT），訂單狀態、代碼與員工已配合本示範調整。既有資料庫會保留原有資料，要拿到新的種子資料請先刪除它；`Define/DatabaseSettings.xml` 以 `|DataDirectory|` 指定檔名，後端把它指向那裡。刪除該檔即可重新建表灌種子。舊版留在 `Polhem.Northwind.Server/` 的 `northwind.db` 不再被讀取，可以刪除。
>
> 桌面與行動前端用框架預設的 `FileEndpointStorage` 記住 endpoint 與 API 金鑰：本機應用程式資料目錄下、以該 head 的進入點組件命名的個人資料夾（例如 `Polhem.Northwind.Desktop`）。各平台的目錄位置見 `Polhem.UI.ApiBridge` 中 `FileEndpointStorage` 的說明。瀏覽器前端則改存在 `localStorage`。

## 執行畫面

四個 Avalonia head 渲染同一張訂單表單 —— 同一份定義、同一套控件，差別只在最外層的平台殼。

**桌面與 Browser（WASM）：**

| 桌面 | Browser |
|---|---|
| ![桌面 — 訂單單筆](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/desktop-order-detail.png) | ![Browser — 訂單單筆](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/browser-order-detail.png) |

**iOS 與 Android：**

| | iOS | Android |
|---|---|---|
| **訂單清單** | ![iOS — 訂單清單](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/ios-order-list.png) | ![Android — 訂單清單](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/android-order-list.png) |
| **訂單單筆** | ![iOS — 訂單單筆](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/ios-order-detail.png) | ![Android — 訂單單筆](https://github.com/polhem-dev/polhem/raw/main/apps/Polhem.Northwind/docs/images/android-order-detail.png) |

## 表單清單

| 選單 | ProgId | 資料表 | 層級 | 重點 |
|------|--------|--------|------|------|
| Categories | `Category` | `ft_category` | 業務 | 純主檔，零程式碼 |
| Suppliers | `Supplier` | `ft_supplier` | 業務 | 純主檔 |
| Customers | `Customer` | `ft_customer` | 業務 | 純主檔 |
| Shippers | `Shipper` | `ft_shipper` | 業務 | 純主檔 |
| Products | `Product` | `ft_product` | 業務 | **雙 lookup**（Supplier + Category） |
| Departments | `Department` | `st_department` | 框架系統 | 沿用的框架表 |
| Employees | `Employee` | `st_employee` | 框架系統 + 擴充 | 框架欄位 + `title` / `hire_date`；`dept` lookup 一併帶出部門經理作為主管 |
| Orders | `Order` | `ft_order` + `ft_order_detail` | 業務（master-detail） | **主表三 lookup**（Customer / Employee / Shipper）+ 每列**商品 lookup**，並回呼帶回單價；唯一的 `OrderBO` |
| Audit Rules | `AuditRule` | `st_audit_rule` | 框架系統 | 逐張表單的稽核覆寫，位於 Administration 下；框架的業務物件 |
| Permission Models | `PermissionModel` | `st_permission_model` 與其規則、成員表 | 框架系統（master-detail） | 公司自己的權限模型；框架的業務物件 |
| Users | `User` | `st_user` | 框架系統 | 公司的帳號；帳號只能停用，不能刪除；框架的業務物件 |
| Roles | `Role` | `st_role` + `st_role_grant` + `st_user_role` | 框架系統（master-detail） | 每個角色的授權與擁有者；框架的業務物件 |

## 框架系統表 vs 業務表（`st_` / `ft_`）

資料表前綴表示**誰擁有這張表，而非它落在哪個資料庫**：

- **`st_` —— 框架／系統表。** 由框架提供、跨應用共用、被框架功能（權限、組織）依賴。`Employee`（`st_employee`）與 `Department`（`st_department`）是框架表。應用把它們的定義從框架預設複製進自己的 `Define/`（與開新專案 scaffold 的方式相同），保留標準欄位，再**擴充** —— `Employee` 加上 `title` 與 `hire_date`。
- **`ft_` —— 業務表。** 由本應用定義：`Category`、`Supplier`、`Customer`、`Shipper`、`Product`、`Order`、`Order Details`。

`Order → Employee` 是有趣的跨層連線：業務表（`ft_order`）指向框架系統表（`st_employee`）—— 訂單上的業務員就是框架的員工。

### 落在哪個資料庫（`common` / `company` / `log`）

前綴表示誰**擁有**一張表；另一個獨立的維度表示它落在哪個**資料庫**。`FormSchema` 的 `CategoryId` 選擇資料庫 scope，只有三個值：

- **`company`** —— 各公司獨立的資料：`ft_` 表、組織表 `st_department` / `st_employee`（一家應用的員工屬於該公司），以及帳號、角色與授權（`st_user`、`st_role`、`st_user_access` 與相關的表），因為帳號屬於公司。router 透過 session 的公司解析到公司資料庫。
- **`common`** —— 跨公司共用的框架表：工作階段、cache-notify 訊號、定義儲存、租戶、公司、維運帳號與 API 金鑰。非應用資料。
- **`log`** —— 稽核軌跡：登入、資料異動、檢視、API 與資料庫異常各一張表。它在正式部署通常獨立一個資料庫，因為成長曲線與業務資料不同、讀它的人也不同。

**兩個維度是正交的**：`st_department` / `st_employee` 是框架擁有的表（`st_` 前綴），卻落在 **company** 資料庫，因為一家公司的員工就是那家公司的資料。把「誰擁有」和「放哪裡」綁成同一件事，在多公司部署上會撞牆。

三個分類都登錄在 `Define/DbCategorySettings.xml`，seeder 照著它逐張建表 —— 加一張表因此是純 XML。

三個資料庫都指向同一個 `northwind.db` 檔，兩家公司也共用公司資料庫，每列資料都帶著所屬公司的代號。**分類是框架路由的依據，所以日後要把稽核拆到獨立資料庫，只要改 `DatabaseSettings.xml`；要搬移一家公司，則是搬它的資料並改 `st_company` 資料列指定的資料庫，一份表單定義都不必動。**

### 公司集團

seeder 把 `northwind` 設為部署中唯一租戶的總公司，因此其中的公司是一個集團。它另外建立子公司 `nwasia`（Northwind Asia），它有自己的少量主檔、員工與訂單：

| 帳號 | 所屬公司 | `northwind` | `nwasia` |
|---|---|---|---|
| `demo`、`demo-tw` | `northwind` | 可以進入 | 可以進入（總公司授權） |
| `demo-ro` | `northwind` | 可以進入 | 不能進入 |
| `asia` | `nwasia` | 不能進入 | 可以進入 |

要看效果，先以 `demo` 登入 `northwind` 看訂單，再登出、把公司改成 `nwasia`，用同樣的帳號密碼登入：清單只顯示子公司的資料。訂單清單的**建立者**欄顯示新增每張訂單的帳號，總公司的帳號也看得到。這個值存在 `sys_insert_user_rowid`：`OrderBO` 在新增訂單時寫入，之後保持不變。

既有的 `northwind.db` 會在下次啟動時補上租戶、子公司、授權與新欄位；之前的訂單沒有記錄建立者，顯示為空白。從種子帳號移除的授權或角色，會在下次啟動時補回。如何設定自己的集團，以及其他配置方式，見[部署情境](../../docs/zh-TW/guides/deployment-scenarios.md)。

### 登入時指定公司

帳號屬於某一家公司，所以 `Login` 同時接收公司、帳號與密碼，它建立的 session 就屬於那家公司：客製化代碼、角色、以及 record-scope 的列識別都在登入時讀取。登入畫面一開始就填好 `northwind`；要登入子公司時，把它改成 `nwasia`。

**登入完全跑在框架程式碼上。** 應用沒有替換任何服務，也沒有覆寫任何方法：

- **認證**走框架自己在公司資料庫中的 `st_user` 檢查。seeder 在首次啟動時把 `northwind` 的 `demo`、`demo-tw` 與 `demo-ro` 帳號，以及 `nwasia` 的 `asia` 帳號寫進 `st_user`（既有的 `northwind.db` 缺哪個就補哪個），密碼以 `PasswordHasher` 現算雜湊存入（不是寫死的雜湊值，否則換一次雜湊參數就對不上）。比對帳號密碼在每個部署都一樣，所以那件事屬於框架。
- **公司**是框架自己的 `st_company` 資料列，同樣由 seeder 寫入。`Login` 檢查公司存在且啟用、帳號屬於這家公司或由總公司授權進入，再把角色與員工脈絡快照到 session 上。

`st_user` 那一列同時帶著 `time_zone` 與 `culture`，於是 session 的時區、以及 client 的語言，都取自**使用者**而不是伺服器或部署預設值。Blazor Server head 的畫面是唯一的例外，[說明在該 head 的段落](#網頁前端blazor-server)。

> **不要自己蓋上公司，即使只有一家也一樣。** 本示範早期版本只有一家公司，它在覆寫的 `Login` 裡直接蓋上 `SessionInfo.CompanyId`，而它付出的比省下的多，且兩筆代價都是無聲的。其一，以公司為鍵的查找（例如下面的 per-form 稽核規則）是透過 `st_company` 解出公司的，那張表沒有列就一律回「沒有規則」，每一條規則因此都不生效。其二，框架的登入會把公司寫進 `st_session` 的種子，而**應用自己做不到這件事**；少了它，公司只活在快取裡，伺服器一重啟，客戶端拿回的就是一個認證得過、卻連一張公司分類表單都打不開的 session。

### 稽核：零應用程式碼

稽核在 `SystemSettings.xml` 開啟之後，**每一次登入成功、失敗與鎖定都會自動落進 `st_log_login`**，同樣零應用程式碼：框架的 `Login` 本身就在三個分支各寫一次。demo 把 `UseBackgroundWriter` 設為 `false`，記錄在登入回傳的當下就看得到；正式部署維持預設的批次寫入。

**要稽核哪些表單是逐張決定的，不是一個開關管全部。** `SystemSettings.xml` 訂部署層預設——本示範記異動、不記檢視——而 `st_audit_rule` 逐張覆寫它。seeder 植入三筆規則讓機制看得見：`Order` 與 `Customer` 把檢視記錄**打開**（壓過部署預設）並標為敏感；`Category` 把異動記錄**關掉**，因為參考資料的異動在稽核軌跡裡只是雜訊。其餘表單沒有規則列，直接沿用預設。規則存在公司資料庫，由 Administration 下的 **Audit Rules** 表單維護。

> 這張表單屬於框架的 `AuditRule` 權限模型，本示範把該模型授權給 `OrderClerk`，所以 `demo` 與 `demo-tw` 可以編輯規則，`demo-ro` 打不開。enforcement 是 fail-closed：沒有授權就誰都打不開這張表單。**真實部署應授權給管理者角色**：能編輯這些規則的人，等於能決定什麼被記錄、什麼不被記錄。

## Northwind → polhem 模型對應

Northwind 是正規化的關聯式 schema；polhem 是 `sys_rowid`（Guid）關連模型。本 demo 借用 Northwind 的業務案例與資料，但鍵與關連一律遵循 polhem 慣例：

| Northwind | polhem 慣例 |
|-----------|----------|
| 文字／int 主鍵（`CustomerID='ALFKI'`、`ProductID=17`） | `sys_id`（字串業務代碼）+ `sys_rowid`（Guid 關連鍵）+ `sys_no`（流水號） |
| 名稱欄（`CompanyName`、`ProductName`） | `sys_name` |
| 外鍵（`Orders.CustomerID`） | `customer_rowid`（Guid）+ `RelationProgId="Customer"` + 欄位對應，帶出 `ref_customer_id` / `ref_customer_name` |
| 複合主鍵明細（`Order Details`：OrderID+ProductID） | `sys_rowid` 主鍵 + `sys_master_rowid`（→ Order）+ `product_rowid`（lookup → Product）+ 數量／單價 |
| 員工 | 框架 `st_employee`：框架欄位 + Northwind 資料欄；主管來自部門，而非 `ReportsTo` 員工自關連 |

## 哪些是定義、哪些是框架、哪些是應用程式碼

整個論點濃縮成一張表。

| 行為 | 來源 | 位置 |
|------|------|------|
| 表單版面、欄位編輯器、標籤 | **定義** | `FormLayout`，每張表單一個存檔（`FormLayoutGenerator` 在設計階段依 `FormSchema` 產生初稿）；標籤來自 `FormSchema` |
| 清單欄位與瀏覽 | **定義** | `FormSchema.ListFields` |
| 資料庫表 + 索引 | **定義** | `TableSchema` |
| 新增／修改／刪除分派 | **框架** | `FormBusinessObject` + repository |
| Lookup 對話框、外鍵寫回、JOIN 重載 | **定義 + 框架** | 關連欄位 + `RelationFieldMappings`；框架 `GetLookup` |
| Master-detail 整筆一次儲存 | **框架** | repository，由多表 `FormSchema` 驅動 |
| 訂單的必填欄位、至少一筆明細的檢查、每列金額與訂單總額 | **定義** | `Order.FormSchema.xml`：`Rules`（`FormRule`）與 `ValueExpression` 欄位 |
| 明細挑選商品後帶回的單價 | **定義 + 框架** | `ValueChangeCallback` + 一個 `LookupOnly` 對應；框架 `FieldValueChange` |
| 誰可以新增、讀取、修改、刪除各表單的資料 | **定義 + 框架** | `ProgramSettings.xml`（各表單提供的動作）、`PermissionModels.xml`（各表單屬於哪個模型）、角色資料表；框架負責強制與前端降級 |
| progId 對業務物件與 Repository 的綁定 | **定義** | `ProgramSettings.xml`（型別註冊表） |
| 導航選單（分組表單清單） | **定義** | `MenuSettings.xml` |
| 在地化標題與顯示名稱 | **定義** | `Define/Language/{lang}/{progId}.Language.xml` |
| 各租戶的標題覆寫 | **定義** | `Customize/{customizeId}/Language/…`，逐 key 決定 |
| 登入／工作階段／加密 | **框架** | `SystemBusinessObject`、API 管線 |
| **單據編號、狀態轉移、建立者、庫存警告** | **應用程式碼** | `OrderBO`（全應用唯一的業務邏輯） |

唯一的 C# 業務物件 [`OrderBO`](Polhem.Northwind.Backend/BusinessObjects/OrderBO.cs) 覆寫 `GetNewData`、`DoBeforeSave` 與 `FieldValueChange`，補上一般表單無法表達的規則。其純規則拆到 [`OrderRules`](Polhem.Northwind.Backend/BusinessObjects/OrderRules.cs) 與 [`OrderDataSet`](Polhem.Northwind.Backend/BusinessObjects/OrderDataSet.cs)，不依賴資料庫、與協調流程分離。

它的資料庫查詢放在 [`IOrderRepository`](Polhem.Northwind.Backend/Repositories/IOrderRepository.cs) / [`OrderRepository`](Polhem.Northwind.Backend/Repositories/OrderRepository.cs)，與業務物件綁在**同一筆**註冊表項目上 —— 一支程式、一個業務物件、一個 Repository。這是「表單需要產生式 CRUD 以外的資料存取」時的樣式範本：**擴充** `IDataFormRepository` 而非取代它、衍生自 `DataFormRepository`，BO 端以介面取得（`CreateFormRepository<IOrderRepository>()`）。把 SQL 移出業務物件，也正是這些查詢得以路由到訂單自己的公司資料庫、而非業務物件當初隨手指名那個資料庫的原因。

## 在地化與租戶客製層

訂單表單的標題有兩套來源。英文那套內嵌在 `FormSchema` 的 `Caption`，所以英文根本不需要語系檔
—— 查不到 key 時 schema 自己的字原樣留著。zh-TW 那套來自
`Define/Language/zh-TW/Order.Language.xml`，key 的慣例到處都一樣（`Schema.DisplayName`、
`Table.{表}.DisplayName`、`Field.{欄位}.Caption`）。狀態名稱也是同樣的做法：`status` 欄位內嵌英文的
`ListItems`，並以 `LangEnumName` 指名 `OrderStatus` 列舉；只有 zh-TW 語系檔定義了它，所以英文會退回內嵌的選項。
以 `demo-tw` 登入就會看到：session 的文化取自該帳號的 `st_user` 資料列。

Avalonia client 顯示哪種語言，取決於登入**帳號**的語系：`Login` 回傳 `st_user.culture` 的值，
`ClientInfo.ApplyLoginResult` 再把它設為 client 的 UI 語系。種子寫入的 `demo` 帳號是 `en-US`
（`NorthwindCredentials.Culture`），所以以英文開啟；種子寫入的 `demo-tw` 帳號是 `zh-TW`
（`NorthwindCredentials.ZhTwCulture`）。要看 zh-TW 標題與下面租戶的標題覆寫，登出後改以 `demo-tw` 登入。
Blazor Server head [不套用帳號的文化](#網頁前端blazor-server)，在那裡請於登入畫面選擇繁體中文。

客製層疊在它上面。demo 公司指名了一個客製化代碼（`NorthwindCredentials.CustomizeId`），
登入時被抄進 session，之後每次定義查詢都會**先**看 `Customize/{customizeId}/`、再看套裝的
`Define/`。這個租戶把客戶叫做「經銷商」，所以它的 zh-TW 資源只宣告兩個 key：

```xml
<LanguageItem Key="Field.customer_rowid.Caption" Value="經銷商" />
<LanguageItem Key="Field.ref_customer_name.Caption" Value="經銷商名稱" />
```

表單上其餘欄位照樣解析到套裝資源 —— **語系文字是逐 key 覆蓋，不是整檔取代** ——
所以套裝日後新增的標題，不必動客製檔就會傳到這個租戶。版面與選單則相反（整檔取代），
因為視覺編排做局部合併沒有直覺上的正解。這個租戶也用到了這點：
`Customize/northwind-demo/FormLayout/Order.FormLayout.xml` 取代套裝的訂單版面，主表區塊拿掉了
業務員、貨運商與運費。

有兩個彼此獨立的開關管著這一層，**清掉任一個就回到純套裝部署、其餘行為完全不變**：
session 的客製化代碼，以及 [`NorthwindBackend`](Polhem.Northwind.Backend/NorthwindBackend.cs) 裡的
`PathOptions.CustomizePath`。公司對客製化代碼是**多對一**，所以「多家公司共用一份客製」才是
常態。demo 中只有 `northwind` 有客製化代碼；`nwasia` 沒有，顯示的是套裝定義。

把這些組裝起來是 client 的工作、不是 server 的：API 一律把定義原樣送出，由
`FormDefinitionLoader` 取回兩層、套用疊加，再把在地化後的 schema 交給畫面。整個 client 只有一個
開關 —— `ClientInfo.UseDefinitionLoader`，預設開啟。demo 所用的殼
[`Polhem.UI.Avalonia.Shell`](../../src/Polhem.UI.Avalonia.Shell/README.zh-TW.md) 把 `AddPolhemUIApiBridge()`
註冊到 `UIServices.Provider`，單筆表單、清單與 lookup 對話框都從它註冊的 `IFormDefinitionSource`
讀取定義，而它經由 `ClientInfo.DefinitionLoader` 取得。關掉時，畫面照原樣渲染定義：英文標題，版面也是
`Define/FormLayout/` 裡的套裝版面而非租戶的。

## 終章：三十分鐘加一張 Region 表單，零程式碼

Northwind 有一張 `Region` 表，demo 刻意沒做 —— 留給你自己加。你只會新增**定義檔、設定項目與授權的種子資料列，零程式碼**，重啟後就得到一張完整可用的 CRUD 畫面。

### 1. 資料表 —— `Define/TableSchema/company/ft_region.TableSchema.xml`

Region 是業務資料，所以放在 **company** 分類（`TableSchema/company/`），與其他 `ft_` 表一起。
和所有 company 表一樣，它帶有 `sys_company_id`，記錄資料列屬於哪家公司，唯一索引也以它開頭，
所以共用同一個資料庫的兩家公司都能有代碼為 `N` 的地區。表單的 repository 會自行寫入並依它過濾，
所以下面的表單不列出它。少了這個欄位的資料表，表單一讀取就會失敗。

```xml
<?xml version="1.0" encoding="utf-8"?>
<TableSchema xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" TableName="ft_region" DisplayName="Region">
  <Fields>
    <DbField FieldName="sys_no" Caption="Sequence" DbType="AutoIncrement" />
    <DbField FieldName="sys_rowid" Caption="Row ID" DbType="Guid" />
    <DbField FieldName="sys_company_id" Caption="Company Id" DbType="String" Length="10" />
    <DbField FieldName="sys_id" Caption="Region Code" DbType="String" Length="20" />
    <DbField FieldName="sys_name" Caption="Region Name" DbType="String" Length="50" />
  </Fields>
  <Indexes>
    <DbTableIndex Name="pk_{0}" Unique="true" PrimaryKey="true">
      <IndexFields><IndexField FieldName="sys_no" /></IndexFields>
    </DbTableIndex>
    <DbTableIndex Name="rx_{0}" Unique="true">
      <IndexFields><IndexField FieldName="sys_rowid" /></IndexFields>
    </DbTableIndex>
    <DbTableIndex Name="uk_{0}" Unique="true">
      <IndexFields><IndexField FieldName="sys_company_id" /><IndexField FieldName="sys_id" /></IndexFields>
    </DbTableIndex>
  </Indexes>
</TableSchema>
```

### 2. 表單 —— `Define/FormSchema/Region.FormSchema.xml`

```xml
<?xml version="1.0" encoding="utf-8"?>
<FormSchema xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" ProgId="Region" DisplayName="Region" CategoryId="company" ListFields="sys_id,sys_name">
  <Tables>
    <FormTable TableName="Region" DbTableName="ft_region" DisplayName="Region">
      <Fields>
        <FormField FieldName="sys_no" Caption="Sequence" DbType="AutoIncrement" Visible="false" />
        <FormField FieldName="sys_rowid" Caption="Row ID" DbType="Guid" Visible="false" />
        <FormField FieldName="sys_id" Caption="Region Code" DbType="String" />
        <FormField FieldName="sys_name" Caption="Region Name" DbType="String" />
      </Fields>
    </FormTable>
  </Tables>
</FormSchema>
```

### 3. 版面 —— `Define/FormLayout/Region.FormLayout.xml`

檔名依 progId 命名，不是資料表名。執行階段渲染的就是這個檔，**檔案不存在會失敗** —— 框架不會從 `FormSchema` 推導版面。`FormLayoutGenerator`（或 DefineEditor 工具的 **Generate FormLayout**）可在設計階段依 schema 產生一份初稿，產出後存檔，之後就跟其他定義檔一樣編輯。

```xml
<?xml version="1.0" encoding="utf-8"?>
<FormLayout xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema" LayoutId="Region" ProgId="Region" Caption="Region">
  <Sections>
    <LayoutSection Name="Main" Caption="Region">
      <Fields>
        <LayoutField FieldName="sys_id" Caption="Region Code" />
        <LayoutField FieldName="sys_name" Caption="Region Name" />
      </Fields>
    </LayoutSection>
  </Sections>
</FormLayout>
```

### 4. 註冊資料表 —— 加到 `Define/DbCategorySettings.xml` 的 company 分類

```xml
<TableItem TableName="ft_region" DisplayName="Region" />
```

這讓 seeder 在下次啟動時建立此表（它會把此處註冊的每一張表，建到該分類對應的資料庫）。

### 5. 註冊程式並授權 —— 加到 `Define/ProgramSettings.xml`

```xml
<ProgramItem ProgId="Region" DisplayName="Regions" Actions="Create Read Update Delete" />
```

`ProgramSettings.xml` 是型別註冊表：列出每個 progId、它提供的動作，以及綁定於它的型別 —— 一個業務物件與一個 Repository。表單要能使用，靠的是 `Actions`：沒有項目的 progId，或項目上沒有 `Actions`，就不提供任何動作，對它的呼叫一律被拒絕。型別則可省略，省略時用框架預設（`FormBusinessObject` 與預設的表單 Repository）。本專案只有 `Order` 綁定自己的型別，`AuditLog` 則指名框架的稽核記錄業務物件。

使用者還需要一個授予這些動作的角色。`PermissionModels.xml` 沒有模型包含 Region，所以它自成一個模型 `Region`。把授權加進 `Polhem.Northwind.Backend/SeedData/RoleGrant.json` 的陣列，一個動作一列（1 新增、2 讀取、4 修改、8 刪除），seeder 會在下次啟動時寫入：

```json
{ "role_id": "OrderClerk", "model_id": "Region", "action": "1", "scope": "0" },
{ "role_id": "OrderClerk", "model_id": "Region", "action": "2", "scope": "0" },
{ "role_id": "OrderClerk", "model_id": "Region", "action": "4", "scope": "0" },
{ "role_id": "OrderClerk", "model_id": "Region", "action": "8", "scope": "0" }
```

也可以不改這個檔，重啟後以 `demo` 在 **Roles** 表單把同樣的授權加給 `OrderClerk`，再重新登入。

### 6. 放上選單 —— 加到 `Define/MenuSettings.xml`

```xml
<MenuEntry Id="region" Caption="Regions" Order="60" ProgId="Region" />
```

放進 `master-data` 資料夾內。`Id` 是節點的 key、需全樹唯一；它與 `ProgId` 分離，因此同一支程式可以出現在選單的多個位置。

### 7. 重啟

重啟 server（它會建立 `ft_region`）與桌面前端。以 `demo` 登入：**Regions** 現在出現在左側選單的 Master Data 之下，具備可用的清單、新增、修改、刪除，以及來自 `uk_` 索引、依公司區分的唯一代碼檢查 —— 全部來自定義修改與授權，不寫任何程式碼。

想在不啟動 demo 的情況下建立資料表，可執行 `dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Server -- db upgrade --table ft_region`，
或用 DefineEditor 的 **Upgrade Database**；兩者開啟的都是執行中宿主使用的同一個 `northwind.db`。

### 或者用 Excel 描述

步驟 1 到 6 除了步驟 5 的授權，也可以由活頁簿產生。`dotnet polhem forms template --out Region.xlsx` 會寫出空白活頁簿；填好 Form 工作表與
欄位後，執行 `dotnet polhem forms import Region.xlsx --define apps/Polhem.Northwind/Define`，就會寫出上述所有檔案，
系統欄位與資料表名稱依慣例自動補上，表單也會連同動作一起註冊。之後照步驟 5 加上授權，再照步驟 7 重啟。見 [用 Excel 建模表單](../../docs/zh-TW/guides/excel-form-modeling.md)。

## 專案結構

```
apps/Polhem.Northwind/
├── Define/                       定義 —— 真實來源（非專案，由 server 讀取）
│   ├── FormSchema/               每張表單一個檔
│   ├── FormLayout/               每張表單一個存檔的版面
│   ├── TableSchema/{common,company,log}/  一個分類一個資料夾
│   ├── SystemSettings.xml        部署設定（稽核、安全金鑰、預設值）
│   ├── CurrencySettings.xml      幣別與其進位規則
│   ├── DatabaseSettings.xml      common + company + log 三個資料庫
│   ├── DbCategorySettings.xml    各分類有哪些表（驅動建表）
│   ├── ProgramSettings.xml       型別註冊表（progId 對業務物件 + Repository）
│   ├── PermissionModels.xml      各表單綁定的權限模型
│   ├── MenuSettings.xml          導航選單（資料夾、排序、標題）
│   └── Language/{lang}/          在地化標題，每個 progId 一個檔
├── Customize/{customizeId}/      租戶客製層（結構與 Define/ 相同，只放要覆寫的檔）
├── Polhem.Northwind.Backend/        兩個 host 共用的後端：OrderBO、它的 Repository、seeder 與種子資料
├── Polhem.Northwind.Server/         後端的 JSON-RPC host，給 Avalonia 與 Blazor WebAssembly head 使用
├── Polhem.Northwind.Blazor/         Blazor Server head（Polhem.Web.Blazor.Mud），在同一個行程執行後端
├── Polhem.Northwind.BlazorFluent/   改用 Polhem.Web.Blazor.Fluent 的同一個應用程式，由 Polhem.Northwind.Blazor 掛在自己的路徑下
├── Polhem.Northwind.BlazorWasm/     Blazor WebAssembly head（Polhem.Web.Blazor.Mud），是 server 的 JSON-RPC client
├── Polhem.Northwind.BlazorFluentWasm/  同一個 Blazor WebAssembly head，改用 Polhem.Web.Blazor.Fluent
├── Shared/                          公開示範網站上各前端的路徑與它們之間的連結，以及 Blazor head 加上「由 Polhem 打造」那行的版面
├── Polhem.Northwind.UI/             NorthwindApp：demo 給共用殼（Polhem.UI.Avalonia.Shell）的選項
├── Polhem.Northwind.Desktop/        桌面進入點（Avalonia.Desktop）
├── Polhem.Northwind.Browser/        網頁進入點（Avalonia WASM）
├── Polhem.Northwind.iOS/            iOS 進入點（Avalonia.iOS）
├── Polhem.Northwind.Android/        Android 進入點（Avalonia.Android）
└── Dockerfile                       把公開示範網站包成一個容器
```
