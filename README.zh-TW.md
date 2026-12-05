# Polhem Framework

[English](README.md)

[![Build CI](https://github.com/polhem-dev/polhem/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem)

Polhem Framework 是一套採用 **N-Tier + Clean Architecture + MVVM** 混合模式的企業資訊系統開發框架，以**定義導向架構（Definition-Driven Architecture）**為核心，以 `FormSchema` 作為系統唯一定義來源（Single Source of Truth），統一驅動 UI 配置、資料表結構與業務驗證規則。

> 📌 *N-Tier* 指超過三層的邏輯分層架構，在 Polhem 中實際拆分為五層（表現層、API 呼叫層、業務邏輯層、資料存取層、資料庫層），各層職責明確分離，更能因應複雜企業需求。

所有套件目標框架為 **`net10.0`**。

## 🎬 影片示範

| Polhem + Avalonia | Polhem + Blazor Server |
|---|---|
| [![Polhem + Avalonia 3 分鐘精華版](https://img.youtube.com/vi/OAlAgAuGdKE/hqdefault.jpg)](https://youtu.be/OAlAgAuGdKE) | [![Polhem + Blazor Server 精華版](https://img.youtube.com/vi/ek5rZvSzMfI/hqdefault.jpg)](https://youtu.be/ek5rZvSzMfI) |
| 用 `polhem-avalonia` 範本建立專案、在 Excel 描述表單、用 DefineEditor 匯入，同一套系統在桌面、網頁、iOS 與 Android 執行。修改活頁簿再匯入一次，系統就跟著改變。 | 用 `polhem-blazor-server` 範本建立單一 Blazor Server 專案，匯入同樣的活頁簿就能以網站執行。在 DefineEditor 調整版面，重新開啟表單就生效，從寬螢幕到手機都適用。 |
| [精華版](https://youtu.be/OAlAgAuGdKE)（3 分鐘）· [完整版](https://youtu.be/5WjUTwoPyGw)（約 10 分鐘） | [精華版](https://youtu.be/ek5rZvSzMfI)（2.5 分鐘）· [完整版](https://youtu.be/HwQXMhrWtKM)（約 7 分鐘） |
| 以 Polhem 1.9.0 錄製 | 以 Polhem 1.11.0 錄製 |

英文旁白，附英文與繁體中文字幕。

| 從文件到表單 |
|---|
| [![用 AI 把紙本單據變成可登打的 .NET 表單](https://img.youtube.com/vi/ULkowf0RFhA/hqdefault.jpg)](https://youtu.be/ULkowf0RFhA) |
| 把手上現有的單據（PDF、Word 或照片）匯入 DefineEditor，由 AI 模型和你一起擬出表單，包括表頭、明細、合計，以及從其他表單挑選資料的關聯欄位。用白話調整、產生定義，表單就能登打。 |
| [觀看](https://youtu.be/ULkowf0RFhA)（3 分鐘，中文旁白）· [英文版](https://youtu.be/hkt_KAwcVro)（3.5 分鐘） |
| 以 Polhem 1.15.0 錄製 |

## 🚀 線上試用

不必安裝，[Polhem.Northwind](https://github.com/polhem-dev/polhem/blob/main/apps/Polhem.Northwind/README.zh-TW.md) 示範就在線上：

| 前端 | 網址 |
|------|------|
| Blazor Server，MudBlazor | <https://polhem-northwind.onrender.com/> |
| Blazor WebAssembly，MudBlazor | <https://polhem-northwind.onrender.com/wasm/> |
| Blazor Server，Fluent UI | <https://polhem-northwind.onrender.com/fluent/> |
| Blazor WebAssembly，Fluent UI | <https://polhem-northwind.onrender.com/fluent-wasm/> |
| Avalonia（WebAssembly） | <https://polhem-northwind.onrender.com/web/> |

帳號密碼都是 `demo`（唯讀帳號是 `demo-ro`，密碼一樣是 `demo`）。網站放在免費主機上，閒置一段時間後第一次開啟要等大約一分鐘，服務重啟後資料會回到初始狀態。

## ✨ 特色

- **定義導向架構（Definition-Driven Architecture）**：以 `FormSchema` 作為系統唯一定義來源，自動推導 UI 配置（`FormLayout`）、資料表結構（`TableSchema`）與驗證規則，定義一處即全層同步。
- **N-Tier + Clean Architecture + MVVM**：支援表現層、API 層、業務邏輯層（BO）與資料存取層的清晰分離，針對企業資訊系統從各模式取用最適合的概念。
- **跨平台支援**：所有套件採用 `net10.0`，支援現代 .NET 執行環境。
- **多資料庫支援**：內建 SQL Server、PostgreSQL、SQLite、MySQL、Oracle 五種 dialect，由 host 應用程式按需註冊。
- **模組化組件**：根據職責切分為多個元件，靈活組合、降低耦合。
- **開發加速器**：透過可重用基底類別與 FormSchema 驅動的 CRUD，大幅減少重複程式碼。
- **慣例於建置期把關**：Roslyn analyzer 隨套件自動註冊，把框架慣例——資料庫 scope 選擇、定義檔跨檔一致性、wire 合約形狀——變成同時指出原因與修法的建置期診斷。詳見 [Analyzer 規則](docs/zh-TW/reference/analyzer-rules.md)。

## 📐 架構總覽

關於 Polhem 的分層架構、資料流與設計決策，請參閱[架構總覽文件](docs/zh-TW/architecture/architecture-overview.md)。

關於 API 合約與 BO 參數的設計原則（Request/Response 與 Args/Result 的使用方式），請參閱 [API/BO 合約設計原則](docs/zh-TW/api/api-bo-contract-design.md)。所有對外公開 API 方法的清單（含每方法 `[ApiAccessControl]` 設定）見 [API 方法參考](docs/zh-TW/api/api-method-reference.md)。

從 JavaScript / TypeScript 前端（React、Vue、Angular、vanilla — 前端無 .NET）呼叫 JSON-RPC API，請參閱 [JSON-RPC 前端整合指引](docs/zh-TW/api/jsonrpc-frontend-integration.md)。

完整開發者文件索引請見 [docs/zh-TW/README.md](docs/zh-TW/README.md)。

## 📦 組件說明

下列每個組件都以同名的 NuGet 套件發佈。JSON-RPC 伺服端從其中兩個開始，再加上提供 HTTP 端點的 `Polhem.JsonRpc.AspNetCore`：

```bash
dotnet add package Polhem.Hosting
dotnet add package Polhem.JsonRpc.AspNetCore --version 1.4.0
dotnet add package Polhem.Db
```

接下來的步驟見[快速上手](docs/zh-TW/getting-started/getting-started.md)。

> **1.x 的 minor 版可能含破壞性變更**，每一項都會在[變更記錄](CHANGELOG.zh-TW.md)標示，遷移步驟寫在該版的發佈說明。
> 請把套件鎖定在一個 minor 版內，例如 `Version="[1.5,1.6)"`。自 2.0.0 起依循語意化版本。

### 共用（前端 / 後端）

| 套件 | 說明 |
|---|---|
| [Polhem.Core](https://www.nuget.org/packages/Polhem.Core) | 提供基礎函式與工具（序列化、加密等），作為共通基礎模組。 |
| [Polhem.Definition](https://www.nuget.org/packages/Polhem.Definition) | 定義系統結構化資料，包含 FormSchema、欄位結構描述與版面配置。 |
| [Polhem.Expressions](https://www.nuget.org/packages/Polhem.Expressions) | 可攜、沙箱化的運算式求值引擎（DynamicExpresso 封裝），供計算欄與驗證規則使用；後端存檔與 Avalonia、Blazor 前端的即時預覽共用，兩端算法一致。 |
| [Polhem.Api.Contracts](https://www.nuget.org/packages/Polhem.Api.Contracts) | 前後端共用的資料契約（請求 / 回應模型）與表單連接器契約（`IFormApiConnector`）。 |
| [Polhem.Api.Core](https://www.nuget.org/packages/Polhem.Api.Core) | 前後端共用的 API wire 層：請求與回應訊息、Payload 加解密與序列化管線。 |

### 後端

| 套件 | 說明 |
|---|---|
| [Polhem.Repository.Abstractions](https://www.nuget.org/packages/Polhem.Repository.Abstractions) | 定義業務層存取資料層的介面契約，作為 Business Object 與 Repository 之間的邊界。 |
| [Polhem.ObjectCaching](https://www.nuget.org/packages/Polhem.ObjectCaching) | 執行階段快取 FormSchema 定義資料與衍生資料，提升系統效能。 |
| [Polhem.Db](https://www.nuget.org/packages/Polhem.Db) | 封裝資料庫操作邏輯，支援動態 SQL 命令產生與連線綁定；內建 SQL Server、PostgreSQL、SQLite、MySQL、Oracle 五種 dialect。 |
| [Polhem.Repository](https://www.nuget.org/packages/Polhem.Repository) | 提供共用的 Repository 基底類別與 FormSchema 驅動的資料存取機制。 |
| [Polhem.Business](https://www.nuget.org/packages/Polhem.Business) | 實作業務邏輯核心（Business Object / BO），負責 Use Case 工作流程。 |
| [Polhem.Api.Server](https://www.nuget.org/packages/Polhem.Api.Server) | JSON-RPC API 的伺服器端：把呼叫派送到商業物件、API 金鑰與授權檢查、方法層級存取控制，以及錯誤對應。 |
| [Polhem.Hosting](https://www.nuget.org/packages/Polhem.Hosting) | Composition root — 提供 `AddPolhemFramework` 擴充方法，將所有後端服務註冊至 `IServiceCollection`（不依賴 ASP.NET Core），可用於 ASP.NET Core、WinForms、Console、Worker Service 等各種宿主。 |

### 前端

| 套件 | 說明 |
|---|---|
| [Polhem.Api.Client](https://www.nuget.org/packages/Polhem.Api.Client) | 提供 API client，支援以同程序或 HTTP 呼叫後端 Business Object（`PolhemApiClient.CreateLocal` / `CreateRemote`）。 |
| [Polhem.UI.Core](https://www.nuget.org/packages/Polhem.UI.Core) | 所有前端（含 Blazor head）共用的前端層：UI 服務合約（`UIServices` / `IUserContext` / `IFormDefinitionSource`）、表單值規則（`FormValueBinding`）、各 head 綁定的 `FormDataObject` 與權限能力解析器。不含傳輸，只透過 `Polhem.Api.Contracts` 接觸後端。 |
| [Polhem.UI.ApiBridge](https://www.nuget.org/packages/Polhem.UI.ApiBridge) | 把單一使用者的前端接上 Polhem 後端：用戶端連線狀態（`ClientInfo`）、endpoint 與 API 金鑰持久化（`IEndpointStorage` / `FileEndpointStorage`），以及以 `AddPolhemUIApiBridge()` 註冊、以 API 實作的 `Polhem.UI.Core` 服務。不適用多使用者 host。 |
| [Polhem.UI.Avalonia](https://www.nuget.org/packages/Polhem.UI.Avalonia) | Avalonia 控制項套件，適用桌面（Windows / macOS / Linux）、瀏覽器（WebAssembly）、iOS 與 Android head，提供 FormSchema 驅動控制項（`FormView` / `ListView` / `GridControl` 加上一組 field editor 與 `FormScope` ambient 綁定，皆以 `FormDataObject` 為資料中樞）。單一 `net10.0` TFM；下限版本鎖在 Avalonia 12.0.0 + DataGrid 12.0.0。 |
| [Polhem.UI.Avalonia.Shell](https://www.nuget.org/packages/Polhem.UI.Avalonia.Shell) | 現成的 Avalonia 前端：連線、登入公司，並開啟伺服器選單上的每張表單。桌面、瀏覽器、iOS 與 Android head 共用；應用程式繼承 `ShellApplication` 即可。 |
| [Polhem.Web.Blazor](https://www.nuget.org/packages/Polhem.Web.Blazor) | Blazor head 的共用層（元件與欄位編輯器基底、`BlazorUserContext`），不含 UI 框架與宿主。 |
| [Polhem.Web.Blazor.Mud](https://www.nuget.org/packages/Polhem.Web.Blazor.Mud) | Blazor head 的 MudBlazor UI 套件：表單頁、版面、Grid、欄位編輯器、對話框與外殼。 |
| [Polhem.Web.Blazor.Fluent](https://www.nuget.org/packages/Polhem.Web.Blazor.Fluent) | Blazor head 的 Fluent UI 套件，頁面與行為都和 MudBlazor 套件相同。 |
| [Polhem.Web.Blazor.Server](https://www.nuget.org/packages/Polhem.Web.Blazor.Server) | Blazor head 的 Blazor Server 宿主：Local 或 Remote 模式的 circuit client，以及外殼的註冊與語系端點。 |
| [Polhem.Web.Blazor.Wasm](https://www.nuget.org/packages/Polhem.Web.Blazor.Wasm) | Blazor head 的 Blazor WebAssembly 宿主：遠端 client 與外殼的語系切換。 |

### 表單草擬

| 套件 | 說明 |
|---|---|
| [Polhem.Definition.Drafting](https://www.nuget.org/packages/Polhem.Definition.Drafting) | 以和 AI 模型的對話，從紙本文件（PDF、Word 文件或照片）草擬表單：讀取文件、執行模型用來修改草稿的工具，並以固定規則把草稿轉成 `FormSchema`。可接任何 `IChatClient`；應用程式提供既有表單與驗證（`IFormDraftingHost`）。見[從文件草擬表單](docs/zh-TW/guides/document-form-drafting.md)。 |
| [Polhem.AI.Claude](https://www.nuget.org/packages/Polhem.AI.Claude) | 表單草擬的 Claude 提供者：以 Anthropic SDK 實作的 `IChatClient`，使用 `ant auth login` 或 `ANTHROPIC_API_KEY` 的憑證，並在不讀取憑證內容的情況下回報用的是哪一個。 |

### Tooling（dotnet tool 與範本）

| 套件 | 安裝 | 說明 |
|---|---|---|
| [Polhem.Cli](https://www.nuget.org/packages/Polhem.Cli) | `dotnet tool install -g Polhem.Cli` <br/>升版：`dotnet tool update -g Polhem.Cli` | 框架 CLI，命令名 `dotnet polhem`：materialize 框架預設的定義檔、產生 `SystemSettings.xml` 所用的受保護金鑰，以及處理表單活頁簿。各命令見 [Polhem.Cli README](tools/Polhem.Cli/README.zh-TW.md)；`dotnet polhem --help` 會列出它們。 |
| [Polhem.DefineEditor](https://www.nuget.org/packages/Polhem.DefineEditor) | `dotnet tool install Polhem.DefineEditor`（本機工具） | 定義檔的桌面編輯器，命令名 `dotnet polhem-define [DefinePath]`；可從 Excel 活頁簿匯入表單，或與 Claude 對話從文件草擬表單。見 [DefineEditor README](tools/DefineEditor/README.zh-TW.md)。 |
| [Polhem.DbManager](https://www.nuget.org/packages/Polhem.DbManager) | `dotnet tool install -g Polhem.DbManager` | 資料庫管理工具，命令名 `polhem-db`：依定義資料夾建立、檢查與升級資料庫，支援所有資料庫，不需要專案。DefineEditor 需要時會執行它。見 [DbManager README](tools/DbManager/README.zh-TW.md)。 |
| [Polhem.Templates](https://www.nuget.org/packages/Polhem.Templates) | `dotnet new install Polhem.Templates` | 建立新 Polhem 應用程式的 `dotnet new` 範本：`polhem-avalonia`，以及使用 MudBlazor 或 Fluent UI 的 Blazor Server 與 Blazor WebAssembly 網站。見 [Polhem.Templates README](tools/Polhem.Templates/README.zh-TW.md)。 |

## 🚀 Quick Start

30 秒看到 Polhem 跑起來：

```bash
# Northwind 的 Blazor Server head：後端在同一個 process、SQLite
dotnet run --project apps/Polhem.Northwind/Polhem.Northwind.Blazor
```

想不接後端直接瀏覽控制項，見 [`samples/README.zh-TW.md`](samples/README.zh-TW.md) 的 DemoCenter。

想建自己的專案？[快速上手](docs/zh-TW/getting-started/getting-started.md)從一個空資料夾走完同一件事 —— 套件、`DefinePath`、DI 接線、第一個商業物件，再由用戶端呼叫。

## 🌟 完整示範應用 — Polhem.Northwind

[`apps/Polhem.Northwind`](apps/Polhem.Northwind/README.zh-TW.md) 是最完整的示範應用：經典 Northwind 進銷存案例，**幾乎完全由定義組成**（主檔表單、含 lookup 的主從訂單、僅一個手寫商業物件，其餘皆 XML）。同一套共用 `Polhem.Northwind.UI` 跑在 **四個 Avalonia head** —— Desktop、Browser（WASM）、iOS、Android —— 連同一個 JSON-RPC 後端。另有 **四個 Blazor head** —— Server 與 WebAssembly，各有 MudBlazor 與 Fluent UI 版本 —— 以同一份定義開啟同樣的表單。

四個 Avalonia head 渲染同一張訂單表單 —— 同一份定義、同一套控件，差別只在最外層的平台殼：

| 桌面 | Browser（WASM） |
|---|---|
| <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/desktop-order-detail.png" alt="桌面 — 訂單單筆" width="420"> | <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/browser-order-detail.png" alt="Browser — 訂單單筆" width="420"> |

| iOS | Android |
|---|---|
| <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/ios-order-detail.png" alt="iOS — 訂單單筆" width="200"> | <img src="https://raw.githubusercontent.com/polhem-dev/polhem/main/apps/Polhem.Northwind/docs/images/android-order-detail.png" alt="Android — 訂單單筆" width="200"> |

更多畫面、表單清單與執行方式：[`apps/Polhem.Northwind/README.zh-TW.md`](apps/Polhem.Northwind/README.zh-TW.md)。

## 💡 範例程式

控制項 DemoCenter 集中在 repo 內 [`samples/`](samples/README.zh-TW.md) 目錄底下，每個 UI 框架一個，主題與案例相同，方便對照同一控制項在不同框架的行為。完整應用見 `apps/Polhem.Northwind`。以 `dotnet build samples/Polhem.Samples.slnx` 建置（獨立於主 `Polhem.slnx`，不影響主 CI / build 時間）。

| 類別 | Demo | 重點 |
|------|------|------|
| Avalonia | [`Avalonia.DemoCenter`](samples/Avalonia.DemoCenter/README.zh-TW.md) | 依主題分類的控制項 demo center：導覽樹（主題 → 案例）+ Demo/Source 分頁 + 淺色/深色工具列；涵蓋資料繫結、唯讀必填、FormMode、Layout、Grid、原生 vs 繼承比對（`Polhem.UI.Avalonia`，Semi.Avalonia 佈景，無後端） |
| Blazor | [`Blazor.Mud.DemoCenter`](samples/Blazor.Mud.DemoCenter/README.zh-TW.md) | 同樣的主題與案例，使用 `Polhem.Web.Blazor.Mud`（MudBlazor，無後端） |
| Blazor | [`Blazor.Fluent.DemoCenter`](samples/Blazor.Fluent.DemoCenter/README.zh-TW.md) | 同樣的主題與案例，使用 `Polhem.Web.Blazor.Fluent`（Fluent UI，無後端） |

## 從 Bee.NET 遷移

Polhem 以新名稱延續 [Bee.NET](https://github.com/jeff377/bee-library) 框架（`Bee.*` 套件），沒有相容層。
升級時要改的地方見[從 Bee.NET 遷移](docs/zh-TW/guides/migrating-from-bee-net.md)。

## 設計決策

設計背後的理由記錄在[架構決策紀錄](maintainers/adr/README.md)。

## 參與貢獻

見 [CONTRIBUTING.md](CONTRIBUTING.md)（英文）。

## 授權

[MIT](LICENSE.txt)。Copyright (c) Polhem contributors。

## 📬 聯絡與關注

Polhem 由 GitHub 上的 [polhem-dev](https://github.com/polhem-dev) 組織維護。

- 提問、想法與作品分享：[GitHub Discussions](https://github.com/polhem-dev/polhem/discussions)
- 錯誤回報與功能需求：[GitHub Issues](https://github.com/polhem-dev/polhem/issues)
