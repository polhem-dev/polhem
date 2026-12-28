<!-- source: en/README.md blob: 050f5b23c3fbc679036c233b1878e199f713dff5 -->
# Polhem 文件

[English](../en/README.md)

`docs/` 存放 Polhem 框架對外公開的開發者文件。以下所列文件皆有英文與繁體中文兩個版本，路徑相同：英文版在 `docs/en/`，繁體中文版在 `docs/zh-TW/`，兩邊的子資料夾一致。英文為源文件，其他語言皆為譯本。

每份譯本的第一行是一段 HTML 註解，記錄它對照的源文件版本（檔案內容的 git blob hash）。源文件改動後，若譯本沒有重新對照並更新這段註解，[`check-docs-i18n.sh`](../../check-docs-i18n.sh) 就會判定該譯本過期。過期譯本會讓 CI 失敗、還是只列報告，依語言而定，設定在該腳本的檔頭。

清單**依讀者所處階段排列**，不依主題。每份文件標示**類型**（教學 / 概念 / 指引 / 參考）。若習慣依主題找，見文末的[依主題查閱](#依主題查閱)。

**閱讀路徑**

- **第一次接觸** → 讀[開始使用](#1-開始使用)三份即可動手。
- **邊做邊學** → 從第 1 章開始跟著[教學](#2-教學)做。
- **想理解設計取捨** → 加讀[核心概念](#3-核心概念)。
- **動手中卡住** → 查[開發指引](#4-開發指引)對應那份。
- **寫欄位、命名、查 API** → 直接翻[查詢參考](#5-查詢參考)。

---

## 1. 開始使用

讀完這三份就能建出第一個應用。

| 文件 | 類型 | 說明 |
|------|------|------|
| [快速上手](getting-started/getting-started.md) | 教學 | 從零建出第一個 Polhem 後端：套件、`DefinePath`、DI 接線、第一張表單與商業物件，再由用戶端呼叫 |
| [架構總覽](architecture/architecture-overview.md) | 概念 | 定義導向架構（Definition-Driven Architecture）的設計理念與實踐模式 |
| [定義檔全景](definitions/definition-files-overview.md) | 概念 | 所有定義檔的全景圖：各自管什麼、彼此怎麼串、改了哪個會影響哪一層 |

> 遇到不熟的術語？另開一頁擺著[術語對照表](reference/terminology.md)。
>
> 想先看框架已經替你做掉哪些事？見[框架機制清單](getting-started/framework-capabilities.md)。

## 2. 教學

一章一章打造一個小型訂單系統。每一章結束時應用程式都能執行，完整程式碼在 [`samples/Tutorial`](../../samples/Tutorial/README.zh-TW.md)。

| 文件 | 類型 | 說明 |
|------|------|------|
| [從零打造 Northwind](tutorials/README.md) | 教學 | 本系列做出什麼、需要什麼，以及各章程式碼的位置 |
| [1. 後端與第一個表單](tutorials/01-backend-and-first-form.md) | 教學 | Blazor Server 網站、SQLite 資料庫，以及由三個定義檔組成的 `Category` 表單 |
| [2. 查詢挑選](tutorials/02-lookups.md) | 教學 | `Supplier` 與 `Product`：關聯欄位與欄位對應，不寫程式 |
| [3. 主檔明細](tutorials/03-master-detail.md) | 教學 | `Customer`，以及含明細的 `Order`：有明細資料表的表單與它的表格 |
| [4. 規則與業務物件](tutorials/04-rules-and-business-object.md) | 教學 | 表單結構描述中的計算欄位與規則，再以 `OrderBO` 處理訂單編號、狀態與庫存警告 |
| [5. 權限](tutorials/05-permissions.md) | 教學 | 權限模型、助理角色與唯讀角色，以及隱藏角色不能做之事的畫面 |
| [6. 多語系與客製化](tutorials/06-languages-and-customization.md) | 教學 | 繁體中文的語系資源，再以客製化為一家公司改掉兩個標題 |
| [7. 兩個前端](tutorials/07-front-ends.md) | 教學 | 同一個後端上的 Blazor 網站與 Avalonia 桌面應用程式 |
| [8. 部署](tutorials/08-deployment.md) | 教學 | 容器映像、來自 `POLHEM_MASTER_KEY` 的主金鑰，以及以 Docker Compose 執行的 PostgreSQL |

## 3. 核心概念

框架為何長成這樣。

| 文件 | 類型 | 說明 |
|------|------|------|
| [FormSchema 驅動的資料庫存取](definitions/formschema-data-access.md) | 概念 | Polhem.Db 如何以 FormSchema 為單位動態產生 SQL，以及它為何不是 ORM |
| [API ↔ BO 契約設計](api/api-bo-contract-design.md) | 概念 | API 契約三層分離（Contracts / API Type / BO Type）與驅動它的命名慣例 |
| [一次 API 呼叫的處理流程](api/api-call-flow.md) | 概念 | 一次呼叫從用戶端 connector 到 business object 再回來：登入時交換的 session 金鑰、方法執行前的檢查，以及 MessagePack 本體怎麼選 |
| [一次串流呼叫的處理流程](api/api-streamed-calls.md) | 概念 | business object 為什麼不做串流，以及要求串流的呼叫者會拿到什麼 |
| [專案相依性全景圖](architecture/dependency-map.md) | 概念 | `src/` 專案之間的相依關係，以及維持相依圖無環的規則 |
| [快取機制](guides/caching.md) | 概念 | 定義快取與資料庫相依快取如何運作：讀取路徑、失效信號，以及跨 process / 多節點的通知表機制 |

## 4. 開發指引

要做某件事時翻這裡。

| 文件 | 類型 | 說明 |
|------|------|------|
| [端到端開發指引](guides/development-cookbook.md) | 指引 | 從定義到 API 的核心開發流程：初始化順序、請求管線、ExecFunc 模式、快取失效 |
| [運算式與規則](definitions/expression-rules.md) | 指引 | 在 FormSchema 以宣告式運算式做欄位運算與存檔/刪除前驗證，取代手寫 BO 程式碼 |
| [租戶客製化](definitions/customization.md) | 指引 | 讓某一家公司得到不同的標題、版面或行為，而不分岔套裝定義：該用哪一種機制、各自怎麼寫、以及什麼不能客製 |
| [權限與授權指南](security/permission-authorization.md) | 指引 | 兩層授權（動作 gate + record scope）的設定與運作：PermissionModels、`FormField.ScopeRole`、roles/grants 三表、讀取過濾與寫入端權威 re-query；另含部署層授權（管的是整個部署的資產，與公司權限互不授予） |
| [API 金鑰管理](security/api-key-management.md) | 指引 | API 金鑰識別的是「呼叫的應用程式」而非使用者：閘門如何自行啟用、誰能管理金鑰、以及輪替流程 |
| [JSON-RPC 前端整合指引](api/jsonrpc-frontend-integration.md) | 指引 | 從 JavaScript / TypeScript 前端呼叫 JSON-RPC API（前端無 .NET）：wire format、認證流程、TypeScript wrapper |
| [Wire 合約](../../wire-contracts/README.md) | 參考 | 由訊息型別產生的 TypeScript 合約 —— 非 .NET 用戶端據以實作的對象 |
| [Wire Fixtures](../../wire-fixtures/README.md) | 參考 | 每個 wire 訊息的 golden body 樣本，供用戶端實作對照驗證 |
| [DatabaseSettings 與 DbCategorySettings 指引](database/database-settings-guide.md) | 指引 | 兩個資料庫相關設定檔的結構、存取方式與運作流程 |
| [部署情境](guides/deployment-scenarios.md) | 指引 | 部署服務誰的公司、各公司是否組成集團、是否共用公司資料庫：四種情境、如何選擇，以及各自的設定步驟 |
| [資料庫 Schema 升級](database/database-schema-upgrade.md) | 指引 | 將定義變更同步到線上資料庫：diff → plan → execute 管線、ALTER vs 重建、乾跑 |
| [平台支援](getting-started/platform-support.md) | 指引 | 支援的 head（桌面、瀏覽器、iOS、Android、Blazor Server）、可用的裁剪與 AOT 設定，以及瀏覽器或行動裝置 head 的檢查清單 |
| [用 Excel 建模表單](guides/excel-form-modeling.md) | 指引 | 在 Excel 活頁簿描述表單，匯入成可執行表單的定義檔：活頁簿的結構、匯入時自動補上的慣例，以及會寫入哪些檔案 |
| [從文件草擬表單](guides/document-form-drafting.md) | 指引 | 在 DefineEditor 中與 Claude 對話，從紙本文件（PDF、Word 文件或照片）草擬表單：憑證、對話視窗、匯入及匯入之後 |
| [清單查詢條件](guides/list-query-conditions.md) | 指引 | 讓使用者逐條加入條件來縮小表單清單：宣告 `QueryFields`、各類欄位可輸入的內容、條件如何組合與比對文字，以及在自己的畫面放入查詢面板 |
| [從 Bee.NET 遷移](guides/migrating-from-bee-net.md) | 指引 | 從 `Bee.*` 套件升級應用程式：改名的套件、命名空間與型別，編譯器不會檢查的名稱、設定，以及切換時會發生的事 |

## 5. 查詢參考

工作中隨手查。

| 文件 | 類型 | 說明 |
|------|------|------|
| [框架機制清單](getting-started/framework-capabilities.md) | 參考 | 單頁列出框架提供的所有機制，依領域分組，每項一行 |
| [術語對照表](reference/terminology.md) | 參考 | 框架中英文術語對照，依層別編排 |
| [API 方法參考](api/api-method-reference.md) | 參考 | 透過 JSON-RPC 對外公開的所有 BO 方法單頁總覽，含 `[ApiAccessControl]` 設定與用途 |
| [框架保留命名](reference/framework-reserved-names.md) | 參考 | 框架擁有的 `st_*` 系統表與保留 `progId` registry |
| [資料庫命名規範](database/database-naming-conventions.md) | 參考 | 表名、欄位、索引、系統欄位的命名規則；跨資料庫大小寫敏感性對照 |
| [資料庫方言差異（DDL）](database/database-dialect-differences.md) | 參考 | 跨方言的 DDL 規則與例外（預設值、nullability、引號、AutoIncrement）；文字/數值欄為何 NOT NULL |
| [時間型別總覽：Date、DateTime、Time](database/temporal-types.md) | 參考 | 三者如何選擇，以及各自在資料庫、`DataSet`、程式碼與三種序列化中的承載方式 |
| [時區處理](database/datetime-timezone.md) | 參考 | UTC 儲存、轉換發生在哪裡、使用者時區的設定，以及自寫 SQL 與非 .NET 用戶端該做什麼 |
| [Analyzer 規則](reference/analyzer-rules.md) | 參考 | 隨套件提供的建置期診斷：規則清單、如何調整嚴重度、版本政策 |
| [開發限制與反模式](architecture/development-constraints.md) | 參考 | 框架的設計限制與禁止事項，亦適合供 AI Coding 工具參考 |

## 6. 深入閱讀

| 目錄 | 說明 |
|------|------|
| [`maintainers/adr/`](../../maintainers/adr/README.md) | 架構決策紀錄 —— 理解「為何這樣設計」的主要來源。索引列出全部 ADR 與其狀態（已採納 / 已取代）。寫給維護者，只有英文 |
| [`changelogs/`](changelogs/) | 根 `CHANGELOG.zh-TW.md` 背後的逐版變更明細 |

---

## 依主題查閱

同一批文件依主題分組。一份文件出現在多個主題是刻意設計。

| 主題 | 文件 |
|------|------|
| **資料庫** | [命名規範](database/database-naming-conventions.md) · [保留命名](reference/framework-reserved-names.md) · [設定指引](database/database-settings-guide.md) · [Schema 升級](database/database-schema-upgrade.md) · [方言差異](database/database-dialect-differences.md) · [FormSchema 驅動存取](definitions/formschema-data-access.md) |
| **定義層** | [定義檔全景](definitions/definition-files-overview.md) · [架構總覽](architecture/architecture-overview.md) · [運算式與規則](definitions/expression-rules.md) · [保留命名](reference/framework-reserved-names.md) |
| **多租戶** | [部署情境](guides/deployment-scenarios.md) · [租戶客製化](definitions/customization.md) · [定義檔全景](definitions/definition-files-overview.md) · [開發指引](guides/development-cookbook.md) · [快取機制](guides/caching.md) |
| **快取與效能** | [快取機制](guides/caching.md) · [開發指引](guides/development-cookbook.md) · [開發限制與反模式](architecture/development-constraints.md) |
| **用戶端 head 與平台** | [平台支援](getting-started/platform-support.md) · [清單查詢條件](guides/list-query-conditions.md) · [JSON-RPC 前端整合](api/jsonrpc-frontend-integration.md) · [開發指引](guides/development-cookbook.md) |
| **API 與前端** | [契約設計](api/api-bo-contract-design.md) · [API 呼叫流程](api/api-call-flow.md) · [串流呼叫](api/api-streamed-calls.md) · [API 方法參考](api/api-method-reference.md) · [JSON-RPC 前端整合](api/jsonrpc-frontend-integration.md) · [權限與授權](security/permission-authorization.md) · [API 金鑰管理](security/api-key-management.md) |
| **型別與時間** | [時間型別總覽](database/temporal-types.md) · [時區處理](database/datetime-timezone.md) |
| **品質與規範** | [Analyzer 規則](reference/analyzer-rules.md) · [開發限制與反模式](architecture/development-constraints.md) · [命名規範](database/database-naming-conventions.md) |

---

## 其他子目錄

不列入上方清單，視需要直接參閱。

- **`maintainers/`**（位於 repo 根目錄）— 寫給 Polhem 維護者的文件：ADR、本 repo 的維運文件（CI / 分支保護）與踩雷誌。只有英文；除了 ADR 以外，與框架使用者無關。
