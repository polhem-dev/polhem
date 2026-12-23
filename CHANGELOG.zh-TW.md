# 版本變更記錄

[English](CHANGELOG.md)

Polhem 套件的重要變更，每個版本只列幾項重點。每個版本都連到 [`docs/zh-TW/changelogs/`](docs/zh-TW/changelogs/) 下的
發佈說明，那裡完整描述每一項變更，並說明每項破壞性變更影響誰、如何遷移。格式依循
[Keep a Changelog](https://keepachangelog.com/zh-TW/1.1.0/)。

> **1.x 的 minor 版可能含破壞性變更**，在這裡以 **破壞性：** 標示，遷移步驟寫在該版的發佈說明。patch 版不會。
> 版號自 2.0.0 起依循[語意化版本](https://semver.org/lang/zh-TW/)。引用套件時請使用不跨 minor 版的範圍，例如
> `[1.6,1.7)`，不要用 `1.*`。這項政策與理由見 [ADR-052](maintainers/adr/adr-052-breaking-changes-in-1-x-minors.md)。

## [Unreleased]

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.17.0.md](docs/zh-TW/changelogs/1.17.0.md)

- **破壞性：** 各套件改用 Polhem.JsonRpc 1.4.0：自己直接參考其套件的應用要一起升版，ProgId `rpc` 不再能被呼叫，`HttpTransport` 不再採用其 `HttpClient` 上設定的 `Accept` 標頭。
- **破壞性：** `SystemSettings.xml` 不再記錄主金鑰來源，改由宿主提供 `IMasterKeyProvider`（預設讀環境變數 `POLHEM_MASTER_KEY`）；仍含 `MasterKeySource` 的檔案會載入失敗。
- **破壞性：** 權限模型改經 `IDefineStorage` 儲存：使用 `DbDefineStorage` 時從 `st_define` 讀取，不再讀 `PermissionModels.xml`；`PermissionModelsCache` 改接收 `IDefineStorage`。
- **破壞性：** 每張表單都經由所屬的權限模型把關：沒有模型的表單在其隱含模型被授權前一律拒絕；`ProgramSettings` 沒有連同 `Actions` 登記的 ProgId 一律拒絕；`ScopeResolver` 改接收 `IPermissionModelService`；移除 POLHEM1008。
- **破壞性：** 移除 `FormSchema.PermissionModelId`：表單改以 `PermissionModels.xml` 中模型的 `Members` 加入模型，仍帶有這個屬性的定義會落到表單的隱含模型。
- **破壞性：** 前端改以 `ProgramCapabilities`（`Login` 新回傳的每個功能的動作）決定表單命令：`IElementCapabilityResolver.Can` 改為 `CanPerform`，`SessionCompanyBinder` 改接收 `IPermissionModelService`。
- **破壞性：** `System.Login` 與 `System.CreateSession` 改為帶公司，並把工作階段在整個生命週期綁定於該公司；移除 `EnterCompany`、`LeaveCompany` 與 `ClientInfo.ApplyEnterCompanyResult`，登入鎖定改以公司加登入帳號為鍵。
- **破壞性：** 登入帳號與儲存的內容除了大小寫以外還有其他差異（例如尾端空白）時，即使資料庫視為相同，`System.Login` 也會拒絕；登入鎖定先前把這些寫法分開計數。
- **破壞性：** 登入鎖定會計入驗證中的密碼，同時送出的請求不再能超過上限；`ILoginAttemptTracker` 新增 `TryBeginAttempt` 與 `EndAttempt`，上限設為 1 時第一次失敗就鎖定。
- **破壞性：** 帳號改存於各公司資料庫的 `st_user`，屬於一家公司，經 `st_user_access` 授權給其他公司；移除 common 的 `st_user` 與 `st_user_company`，既有資料庫要重建，不提供移轉。
- **破壞性：** 移除部署管理員旗標：`SetDeploymentAdmin`、`db seed-admin --no-deployment-admin` 與 `IUserRepository` 一併移除，部署授權改屬於維運帳號。
- **破壞性（wire）：** `LoginRequest` 與 `CreateSessionRequest` 帶 `companyId`，`LoginResponse` 帶公司與能力，並移除 `EnterCompany`、`LeaveCompany` 與 `SetDeploymentAdmin` 的訊息。
- **破壞性：** `st_user_role`、`st_user_query` 與 `st_user_query_default` 改以 row id（`user_rowid`）指向使用者，不再用登入帳號；`UserRoleRow`、`UserQueryOwner`、`CompanyRolePermissions.GetUserRoleIds` 與 `IUserQueryRepository` 隨之調整，既有資料列要在升級前刪除。
- **破壞性：** 部署維運人員有自己的帳號，存於 common 的 `st_operator`，以 `OperatorLogin` 登入且不屬於任何公司；`ICacheDataSourceProvider`、`ICacheContainer`、`ISessionRepository` 與 `ISystemBusinessObject` 新增成員，`AccessTokenValidator` 與 `DeploymentAuthorizationService` 改接收 `IOperatorInfoService`。
- 主機以 `db operator add|disable|reset` 管理維運帳號；Blazor 殼層在 `/operator/sign-in`、Avalonia 殼層以 `--operator` 讓維運人員登入；`SystemApiConnector` 新增 `OperatorLoginAsync` 與 `ChangeOperatorPasswordAsync`。
- **破壞性：** 兩個殼層的維運主控台可管理 API key、查閱所有公司的登入與異常紀錄，以及變更維運人員的密碼；`IAuditLogRepository`、`ICompanyRepository` 與 `IOperatorRepository` 新增或變更成員。
- **破壞性：** 宣告為 `Authenticated` 的方法在行程內同樣需要有效的存取權杖；行程內呼叫只略過保護等級與 `LocalOnly`，`AddOperator`、`DisableOperator` 與 `ResetOperatorPassword` 改為 `Authenticated`。
- **破壞性：** 在行程內管理 API key 或維運帳號、儲存定義或 plugin 綁定、讀取伺服器端定義，或升級、測試資料庫，都需要維運工作階段；公司的工作階段會被拒絕。
- **破壞性：** `System.CreateSession` 只為主機在 `Polhem:ServiceSessions` 列出的帳號建立工作階段，清單預設是空的，並拒絕帶存取權杖的呼叫。
- **破壞性：** 表單存檔會把每個值轉成欄位宣告的型別，無法讀成該型別的值以 `-32602 InvalidParams` 拒絕並指出欄位；`DataFormRepository.Save` 也做同樣的檢查。
- **破壞性：** 表單存檔會拒絕沒有指向 payload 中主檔記錄的明細列，以及加到同一次存檔所刪除主檔的明細列。
- 公司帳號從 Blazor 殼層登出時會結束伺服器上的工作階段：存取權杖從此被拒絕，不再等到期；啟用登入紀錄時也會記下這次登出。
- 在一台伺服器結束的工作階段，其他伺服器在下一次 cache-notify 輪詢後就會拒絕；`st_session` 新增兩個欄位，`ISessionRepository` 與 `ISessionInfoService` 新增成員，多台伺服器必須保持啟用 cache-notify。
- Avalonia 與 Blazor 殼層預先填入上次登入的公司；`PolhemShellOptions.HideCompanyField` 隱藏公司欄位並登入 `DefaultCompanyId`。
- `db seed-admin` 會給管理員 `Administrator` 角色，持有每個權限模型的每個動作；再執行一次會補上之後登記的表單。
- 權限模型以成員列出它的功能，公司可以在自己的資料庫保存自己的模型，`ProgramItem.Actions` 宣告每個功能提供的動作。
- 公司在框架的 `PermissionModel` 表單維護自己的權限模型，每次儲存都會檢查，並清除該公司的權限快照。
- 公司在框架的 `Role` 表單維護角色、其授權與使用者；`db upgrade` 會把既有資料庫的授權與使用者角色連到所屬角色。
- **Breaking：** ProgId `User` 保留給框架的帳號表單，公司在此維護帳號並重設密碼；使用者以 `System.ChangePassword` 變更自己的密碼，`ICompanyUserRepository`、`ISessionRepository` 與 `IEmployeeRepository` 新增或變更成員。
- 框架的 `Employee` 表單可把員工連到登入帳號，儲存時會拒絕其他公司的帳號與已被連結的帳號。
- Blazor 與 Avalonia 前端可從 `User` 表單重設帳號的密碼，新增帳號後會接著要求設定密碼，使用者也能從自己名稱的選單變更密碼。
- 新的分析器規則檢查權限定義：POLHEM1009 回報殘留的 `PermissionModelId`，POLHEM2009 至 POLHEM2011 回報未登記的模型成員、同時屬於兩個模型的 ProgId，以及所屬模型沒有涵蓋其 `Actions` 的功能。
- 後端主機可改從 common 資料庫的 `st_define` 讀取 `SystemSettings` 與 `DatabaseSettings`（在 `Polhem:CommonDatabase` 設定中指定），讓多台主機共用同一份；`polhem-db import` 把定義資料夾寫入該處，其他 `polhem-db` 指令也改讀它。
- business object 不公開串流方法：`PolhemMethodPolicy` 只放行一個參數的方法。
- Fluent UI 套件在慢速連線下會保留正在輸入的日期，不再以較早的內容蓋掉。
- Blazor 套件改需 ASP.NET Core Components 10.0.16，修正 `Microsoft.Extensions.Validation` 的 CVE-2026-136568。
- 匯入表單活頁簿時，「下拉選項」或「關聯帶回欄位」的儲存格內容無效會回報錯誤並停止匯入，不再略過部分內容。
- 在 SQLite 上，沒有異動資料列的指令（例如 DDL），`DbAccess` 回報的影響列數改為 0，不再是同一條連線上先前指令的列數。
- 在 PostgreSQL 上，`date` 欄位和其他資料庫一樣讀成 `DateTime`，不再是 Npgsql 10 回傳的 `DateOnly`；過去含 `Date` 欄位的表單經 MessagePack 讀取會失敗。
- 表單存檔會完整保存 `Currency` 值的四位小數：過去在 Oracle 存檔會失敗，在 PostgreSQL 則會不報錯地捨入成兩位小數。
- Avalonia 12.2.2 與 Semi.Avalonia 12.2.0。
- `polhem-avalonia` 範本的 iOS 用戶端宣告 iOS 27 SDK 要求的 UIKit scene manifest。

## [1.16.0] - 2026-11-20

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.16.0.md](docs/zh-TW/changelogs/1.16.0.md)

- **破壞性：** 參照用的 `Guid` 欄位預設為空 GUID，不再產生 GUID；下一次升級會修改既有欄位，之後 1.15.0 的工具會拒絕該資料庫。
- **破壞性：** `Contains`、`StartsWith`、`EndsWith` 只把 `%` 當萬用字元，`_` 只比對自己。
- **破壞性：** 總計或存檔前規則會讀取的存檔，只能含一筆記錄與該記錄自己的資料列，並須帶主表列、不得改動列 id。
- **破壞性：** 只有框架 UI 套件使用的 UI 型別改為 internal 或移除，物件樹的命令與拖放型別移到 `Polhem.UI.Core.Trees`。
- **破壞性：** 以選用參數結尾的公開成員改用參數物件或多載，運算式函式改以 `ExpressionParameter` 描述參數。
- **破壞性：** `Polhem.AI.Claude` 預設送出中等 effort。
- 表單清單可在側邊窗格下查詢條件，支援標籤、儲存的查詢與「我」，適用 Avalonia、MudBlazor 與 Fluent UI。
- 運算式新增業務函式與帶條件的明細彙總，並以允許清單檢查不受信任作者的運算式。
- `Polhem.Definition.Drafting` 可依白話撰寫表單規則，DefineEditor 以附 AI 助理的對話框編輯規則。
- Avalonia 12.1.6、MudBlazor 9.14.0 與 Fluent UI Blazor 5.1.0。

## [1.15.0] - 2026-11-16

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.15.0.md](docs/zh-TW/changelogs/1.15.0.md)

- **破壞性：** 資料表升級依升級紀錄判定已是最新的資料表，不讀資料庫就視為沒有變更；`db upgrade --full-compare` 會比對每張表。
- **破壞性：** 會遺失資料表一部分的 rebuild 會被拒絕，資料表維持原狀：資料庫獨有的索引，或框架無法對應型別的欄位。
- **破壞性：** SQLite 與 Oracle 的 `Date` 欄位預設為 UTC 當天零點，下一次升級會把既有欄位改過去；在 SQLite 上會重建這些資料表。
- **破壞性：** 名稱只差大小寫的兩個語系檔或資料夾會被視為錯誤；其他情況下，不論請求用哪種大小寫都找得到語系檔。
- 資料表升級把每張表記錄在 `st_table_upgrade`，舊格式版本的工具不再改動被新版本升級過的資料庫。
- `db upgrade` 會回報哪些資料表由紀錄判定，以及上一次失敗或沒有完成的升級。
- rebuild 保留 AutoIncrement 編號與改名欄位的值；SQL Server、MySQL、Oracle 與 SQLite 上的升級不再重複發生。
- 主表欄位的運算式可以用 `Sum`、`Count`、`Min`、`Max` 加總明細列，存檔時計算，Avalonia 與 Blazor head 也即時更新。
- 產生的表單版面讓多行欄位獨占一整列。
- DefineEditor 的草擬對話會顯示 Claude 執行的每個步驟，並以卡片提問，使用者點選即可回答。

## [1.14.0] - 2026-11-14

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.14.0.md](docs/zh-TW/changelogs/1.14.0.md)

- **破壞性變更：** 型別與來源欄位不同的關聯欄位改為建置錯誤（POLHEM2008）。
- **破壞性變更：** 以 `AddPolhemBackend` 建立、沒有設定 `|DataDirectory|` 的 host，SQLite 檔改在定義資料夾旁開啟。
- DefineEditor 能以和 Claude 的對話，從 PDF、Word 文件或照片草擬表單，背後是新套件 `Polhem.Definition.Drafting` 與 `Polhem.AI.Claude`。
- `DateOnly` 篩選值在 SQLite 與 Oracle 能比對日期。
- `polhem-db` 與 DefineEditor 的資料庫升級接受 `|DataDirectory|` 下的 SQLite 路徑。

## [1.13.0] - 2026-11-13

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.13.0.md](docs/zh-TW/changelogs/1.13.0.md)

- **破壞性變更：** 多家公司可以共用一個公司資料庫：每張公司資料表都有 `sys_company_id`，repository、其手寫 SQL 與框架的公司查詢都綁定 session 的公司，且每個請求只讀一次。
- **破壞性變更：** 伺服器預設拒絕更多請求：JSON-RPC 批次、過長的登入資料、session 已過期的行程內呼叫、不是時刻的時刻值，以及未獲權限授權的部門與員工異動。
- **破壞性變更：** 兩個 head 都用的 `FormDataObject`、`IFieldEditor` 與 `GridEditMode` 搬到 `Polhem.UI.Core`，數值格式、清單狀態與註冊相關型別也各自搬到專屬的命名空間。
- **破壞性變更：** 公開介面收窄：只有框架使用的成員改為 internal 或移除，授權判定物件與幾個對照表不能再被替換，`ICompanyRepository` 新增 `GetCompanyDatabases`。
- **破壞性變更：** 兩個 Blazor grid 型別改變形狀：`GridControlBase` 改為非同步釋放，`GridEditorCell` 改收資料列與欄位。
- **破壞性變更：** `DbAccess` 批次失敗時丟出原本的例外，不再包成 `InvalidOperationException`。
- **破壞性（wire）：** 經由 JSON body codec 時，`DateTime` 與 MessagePack 一樣以同一個 UTC 時間點送達，並帶有 `Z`。
- JSON body codec 與 Plain 格式能讀回 MessagePack 所能讀回的內容，包括 Binary 欄與唯讀欄；字串型別的過濾值會依其欄位型別讀取。
- 框架套件改為相依 `Polhem.JsonRpc` 套件的單一確切版本，參考 `Polhem.JsonRpc.AspNetCore` 的應用程式也要用同一版本。
- 稽核與資料存取更穩健：過長或格式不良的稽核值不再讓整批遺失，`DbAccess` 的每個入口都會記錄異常。
- Avalonia 與 Blazor head 重繪更少、共用更多：grid 提交一格或選取卡片只重繪有變動的部分，grid 釋放時會取消訂閱，Avalonia 明細表格自己捲動列，兩個 head 重複的規則只保留一份。
- `PolhemAccessTokenProvider` 標為過時，預計在 2.0 移除。

## [1.12.1] - 2026-11-06

詳細內容：[docs/zh-TW/changelogs/1.12.1.md](docs/zh-TW/changelogs/1.12.1.md)

- DefineEditor 可在編輯器內以作業系統網頁引擎繪製的網頁檢視，顯示 FormLayout 預覽的 Blazor 頁面，與瀏覽器預覽並存。
- DefineEditor 的 FormLayout 編輯器以圖示切換鈕顯示版面與預覽選項。
- Blazor 套件中，在表格儲存格編輯器按 Enter 會寫入值並關閉編輯器，與 Avalonia 表格一致。
- Blazor 表格儲存格開啟編輯器時的點擊，不再讓輸入的內容遺失。
- Blazor 套件中，可編輯的日期與唯讀時一樣依使用者文化顯示。
- Blazor 的唯讀編輯器只保留底線；MudBlazor 中底線與相鄰的可編輯編輯器對齊。
- 同時引用 Fluent UI 的宿主中，MudBlazor 頁面可以捲動。
- Fluent UI 套件以圖示按鈕繪製挑選與表格命令、數字編輯器靠右對齊、資料列放得下時不再出現垂直捲軸，並讓未指定寬度的欄位分配表格寬度。
- Avalonia 表格的文字儲存格垂直置中、數字欄靠右對齊，挑選按鈕與日期選擇器有無障礙名稱。
- `polhem-avalonia` 範本的 Avalonia 瀏覽器前端可以使用嘸蝦米等輸入法；既有專案請從新專案複製 `ime-input-bridge.js` 與 `main.js`。
- 相隔三層的關聯欄位（例如經由員工所屬部門讀出的主管）在存檔後重新讀取與清單中都能讀回，不再出現「Field mapping … is null」錯誤。
- 同步表單時，新的外鍵以其關聯名稱列入清單欄位，而不是清單無法顯示的資料列識別碼。
- 產生的 FormLayout 會把關聯欄位設為唯讀，主檔區段與明細表格皆同。
- 沒有指定格式的數字欄位，從資料庫讀回的值與輸入的相同值顯示一致，不再帶著欄位小數位數的尾端 0（顯示 `0` 而不是 `0.0000`），所有 UI 前端皆同。
- DefineEditor 的關聯對話框中，來源為相關表單關聯欄位的 LookupOnly 列維持為關聯欄位，不再變成儲存欄位。

## [1.12.0] - 2026-11-03

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.12.0.md](docs/zh-TW/changelogs/1.12.0.md)

- **破壞性變更：** Blazor 控制項移到建立在 MudBlazor 上的新套件 `Polhem.Web.Blazor.Mud`，並移除 HTML 控件與 `polhem.css`。`Polhem.Web.Blazor.Server` 現在只是宿主。遷移步驟見發行說明。
- **破壞性變更：** Blazor head 拆成 `Polhem.Web.Blazor` 與 `Polhem.Web.Blazor.Server`。`FormDataObject`、`FieldEditorBase`、`FormScope` 等型別改變命名空間，`CircuitUserContext` 改名為 `BlazorUserContext`。
- 第二個 UI 套件 `Polhem.Web.Blazor.Fluent`，以 Fluent UI Blazor 呈現相同的頁面。
- `Polhem.Templates` 為每種前端都提供範本：Blazor Server 與 Blazor WebAssembly 各有 MudBlazor 與 Fluent UI 版，另有 Avalonia。
- Blazor 與 Avalonia 殼層可在登入畫面顯示連結（`SignInLinks`），Blazor Server 的語言切換會讓掛在 path base 底下的應用程式留在自己的頁面。
- 新增宿主套件 `Polhem.Web.Blazor.Wasm`，讓 Blazor head 搭配 `Polhem.Web.Blazor.Mud` 在瀏覽器中執行。`Polhem.Web.Blazor` 新增 `AddPolhemBlazorClient`，收納宿主套件共用的註冊。
- 在窄螢幕上，Avalonia 的 `ListView` 與 MudBlazor 的 `FormPage` 會在使用者捲動卡片時接續讀取下一頁，Avalonia 最多 5000 筆，Blazor 最多 1000 筆。
- 點選 Avalonia `ListView` 或 Blazor Server `FormPage` 的清單欄位標題時，會由伺服器排序全部資料，而不只是畫面上這一頁。
- MudBlazor `FormPage` 清單可從表頭依欄位篩選，由伺服器處理。
- 在寬螢幕上，MudBlazor `GridControl` 的欄位可以用滑鼠調整寬度與順序。
- Avalonia 與 Blazor Server 的開窗在候選資料超過顯示筆數時會提示，並請使用者輸入關鍵字。
- Avalonia 的 `ListView` 與 Blazor Server 的 `FormPage` 改為逐頁顯示表單資料，提供分頁按鈕與每頁筆數選項，超過伺服器單頁上限的資料不再被無提示地略過。
- `GetLookup` 改依第一個開窗欄位排序候選資料，不再依 `sys_no`。分頁的 `GetList` 會在缺少唯一欄位的排序後補上唯一欄位，跨頁不再重複或漏筆；
  頁碼大到無法計算時回傳空結果，不再失敗或回傳錯誤的資料。
- Blazor Server 的 `FormPage` 與 Avalonia 的 `FormView` 在唯讀記錄上，使用者雙擊關聯欄位或明細格的關聯儲存格且能讀取關聯表單時，以對話框開啟它指向的資料。
- Avalonia 的 `FormView` 對使用者可以處理的訊息（必填欄位未填、驗證訊息、無權開啟的資料）改用警告樣式，不再用錯誤樣式；真正的失敗仍用錯誤樣式。
- Avalonia 的 `ListView` 與 Blazor Server 的 `FormPage` 在刪除記錄前會先確認。將 `ConfirmDelete` 設為 `false` 可關閉。

## [1.11.0] - 2026-10-28

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.11.0.md](docs/zh-TW/changelogs/1.11.0.md)

- 新範本 `polhem-blazor-server` 建立一個在自身行程內執行後端、提供 Polhem 外殼的 Blazor Server 網站。
- `Polhem.Hosting` 新增 `AddPolhemBackend`，在 `IHostApplicationBuilder` 上一次呼叫就從 `Define` 資料夾啟動後端；
  `polhem-avalonia` 的伺服器改用它。
- 各範本的名稱、說明與選項翻譯成繁體中文，在 `dotnet new` 與 C# Dev Kit 使用該語言時顯示。
- `Polhem.Web.Blazor.Server` 新增現成的外殼（`PolhemShellLayout`，以 `AddPolhemShell` 設定）：登入與公司、頂端列、伺服器的選單、
  窄螢幕上可收合的選單，以及英文／繁體中文切換，對應 `Polhem.UI.Avalonia.Shell`。選單裡還沒有表單時，根頁面與選單會說明這一點。
  套件也附帶一份選用的預設樣式表 `polhem.css`。
- 框架預設的 `Department` 與 `Employee` 表單會在清單列出編號、名稱與關聯名稱，先前清單沒有任何欄位；在預設 Employee 表單選取部門
  也不再失敗。`Define` 資料夾已有這兩個 schema 的應用程式會保留舊檔：請手動更新，或刪除後讓它重新寫入。
- `LayoutField` 的 `RowSpan` 與 `ColumnSpan` 會在每個前端的表單生效；表單渲染的版面複本先前把兩者都重設為 1。
- 在 Avalonia 表單與 DefineEditor 的預覽中，跨多列欄位之後的欄位會排在它下方，不再與它重疊。
- DefineEditor 也能在網頁瀏覽器預覽表單版面，由 Blazor Server 元件繪製，尚未存檔的修改會同步；編輯器因此需要 ASP.NET Core runtime。
- 在還沒有 `DbCategorySettings.xml` 的 `Define` 資料夾匯入活頁簿時，會以框架的預設檔為起點，框架的資料表因此維持登記；
  先前若在第一次初始化資料庫之前匯入，建置會對預設表單回報 POLHEM2001。

## [1.10.0] - 2026-10-27

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.10.0.md](docs/zh-TW/changelogs/1.10.0.md)

- **破壞性：** `Polhem.Web.Blazor.Server` 以 `FormLayoutPresenter` 取代 `DynamicForm`。
- **破壞性：** `IExpressionEvaluator` 新增 `Validate`，依變數型別解析運算式而不執行；在框架以外自行實作的 evaluator
  必須實作它。
- **破壞性：** `Polhem.Web.Blazor.Server` 的 `FormPage` 改為一次顯示清單或單筆，以 View、New、Edit、Save、Cancel、Back
  切換，與 Avalonia 的 view 相同；動作失敗時改以提示顯示，不再以錯誤取代表單。
- **破壞性：** 移除 `FormField.LookupProgId` 與 `FormField.LookupFieldMappings`。查詢視窗開啟 `RelationProgId`，
  並依 `RelationFieldMappings` 回寫；仍帶有這兩者的定義檔讀取時會略過它們。
- `FieldMapping.LookupOnly` 標記「查詢選取時回寫、查詢 JOIN 不讀」的關聯對應，讓選取時可以一併帶回其他值，
  例如把員工的部門帶進請假單。
- 標記 `FormField.ValueChangeCallback` 的欄位在使用者變更時，會呼叫所屬表單新增的 `FormBusinessObject.FieldValueChange`，
  Avalonia 與 Blazor 兩端都會把伺服器回傳的值寫回資料列。
- `Polhem.Web.Blazor.Server` 新增欄位編輯器，名稱、契約與行為都和 `Polhem.UI.Avalonia` 的相同；`FormPage` 現在會依表單模式與各欄位的 `AllowEditModes` 決定可否編輯。
- `Polhem.Web.Blazor.Server` 新增查詢流程：`ButtonEdit`、`LookupDialog`、`LookupPanel`。
- `Polhem.Web.Blazor.Server` 透過新的 `FormLiveComputation` 即時重算計算欄位；其 `FormDataObject` 新增新資料列預設值、資料列事件與資料列編輯暫存。
- `Polhem.Web.Blazor.Server` 呈現明細資料表：`GridControl`（儲存格內編輯或編輯表單）、`RowEditPanel`、`RowEditDialog`，由 `FormLayoutPresenter` 與 `FormPage` 顯示；`FormPage` 也會依公司、幣別與單位的 rounding context 預覽數值。
- `Polhem.Web.Blazor.Server` 的 `FormPage` 在 `ProgId` 變更時重新載入、可開啟真實後端列出的資料列，並依新的 per-circuit `CircuitUserContext`
  上的能力隱藏指令、降級敏感欄位。
- Northwind 示範新增在同一個行程執行後端的 Blazor Server head、會回呼帶回商品單價的訂單明細，以及配合新 Order 權限模型的
  唯讀帳號。
- `Polhem.Web.Blazor.Server` 的 `FormPage` 在窄 viewport 上改用精簡版面（主檔單欄、明細以表單編輯），寬度由新的
  `CompactViewportObserver` 在瀏覽器量測。
- 即時計算不再無聲停止：運算式無法評估時，Avalonia 的 `FormView` 與 Blazor 的 `FormPage` 會指出欄位與原因，原因以 `LiveComputationDegradation` 公開。
- `Polhem.UI.Core` 新增兩端共用的欄位規則：`FieldEditRules`、`FieldValueFormatter`、`NumericFieldFormat`、`DateTimeFieldFormat`、`LookupFieldRules`、`LookupDisplay`、`GridCellFormatter`、`FieldCaptionRules`，以及即時計算引擎 `FormLiveComputationEngine`。
- DefineEditor 驗證或存檔表單時，會列出執行時會失敗的 FormSchema 運算式（例如 decimal 欄位寫成 `amount * 1.05`），
  透過新的 `FormExpressionCalculator.ValidateExpressions`。

- DefineEditor 可在對話框中設定存檔欄位的關聯：關聯表單取自方案的 `ProgramSettings`，其主檔欄位各自對應到一個目的欄位
  （資料表缺少時會新增），並可標記 `LookupOnly` 或 `ValueChangeCallback`；套用前會先列出結果會破壞什麼。
- DefineEditor 可從樹狀結構新增與刪除 FormSchema 的規則。
- 同步已有 `zh-TW` 文字的表單時，會為每個新欄位（含關聯欄位）補上可翻譯的標題 key。
- DefineEditor 的最近使用方案改以方案資料夾命名、顯示所在位置、資料夾消失時變暗，並可逐項移除。
- DefineEditor 的 **Databases** 檢視更名為 **Table Schemas**，macOS 的標題列新增側邊欄切換按鈕。
- `Polhem.UI.Avalonia` 的表單與清單檢視改以可關閉的訊息列顯示被拒絕的存檔或規則訊息，並把游標移到第一個未填的必填欄位；
  必填標題也改為依 FormSchema 與 layout 兩者判定。
- `GridControl` 的儲存格內文字編輯改為取代原值：進入編輯時選取整段文字，在已選取的儲存格上按鍵即以該字元開始編輯，
  F2 保留游標在尾端，Escape 放棄編輯。
- `Polhem.UI.Avalonia.Shell` 在手機上把內容保持在螢幕鍵盤上方，並把取得焦點的編輯器捲回可見範圍。
- `PropertyGridControl.ValueEditorProvider` 讓文字或建議輸入的屬性列帶一個按鈕，開啟由宿主提供的編輯器，
  與 `CollectionEditorProvider` 之於集合相同。
- `ListItem.Text` 在沒有設定文字時回傳項目的值，下拉因此顯示值而不是空白選項。
- `polhem-avalonia` 範本的 **Server + Browser** 啟動設定會一併帶起瀏覽器用戶端，不再只起伺服器。

## [1.9.0] - 2026-10-23

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.9.0.md](docs/zh-TW/changelogs/1.9.0.md)

- DefineEditor 可把 FormSchema 新增的欄位同步到它的 TableSchema 與 FormLayout，並只升級該表單的資料表；版面部分由新的 `FormLayoutGenerator.Merge` 處理，表單活頁簿匯入也能使用。
- DefineEditor 的 FormLayout 編輯器可選擇顯示屬性格、預覽或兩者，隱藏屬性格時以對話框編輯屬性；**View › Toggle Side Bar**（⌘B）可收合側欄。
- 在 iOS 與 Android 上，`Polhem.UI.Avalonia.Shell` 一次只顯示一個表單，選單選好後自動收起；新的 `ShellOptions.DefaultThemeVariant` 設定啟動時的主題，新建的範本專案與 Northwind 預設為深色。
- 殼的選單鈕與分頁關閉鈕在瀏覽器端可正常顯示；透過無障礙介面選取的選單項目與樹狀清單列，現在會開啟並跟著切換（`TreeViewExtensions.KeepSelectionSingle`）。

## [1.8.0] - 2026-10-22

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.8.0.md](docs/zh-TW/changelogs/1.8.0.md)

- 表單可以在 Excel 活頁簿中描述，再以 `dotnet polhem forms` 或 DefineEditor 匯入成可執行表單的定義檔；DefineEditor 的精靈可依序匯入多份活頁簿並升級各表單的資料表。
- 新的範本套件 `Polhem.Templates` 以 `dotnet new polhem-avalonia` 建立應用程式：伺服器、Avalonia 桌面用戶端（可另加瀏覽器、iOS 與 Android 用戶端）、定義資料夾、工具，以及初始化資料庫、開啟 DefineEditor、一次啟動全部的 VS Code 工作。
- 新套件 `Polhem.UI.Avalonia.Shell` 是各端共用的現成 Avalonia 前端：連線、登入、開啟伺服器的表單，登出再登入即看到變更過的定義；`Polhem.UI.Avalonia` 新增 `VisualStudioTheme`。
- DefineEditor 以 dotnet tool `Polhem.DefineEditor` 發佈；新的 dotnet tool `Polhem.DbManager` 不需專案即可對定義資料夾執行 `db` 指令，並新增 `db check` 與 `db upgrade --table <名稱>`。
- DefineEditor 即時預覽正在編輯的 FormLayout（透過新的 `FormLayoutPresenter`）、顯示 TableSchema 的 CREATE TABLE 語法、側欄可切換檔案／功能／資料表，並改用 VS Code 的配色。
- 由明細表產生的 TableSchema 會替 `sys_master_rowid` 建立索引（`fk_{0}_master`），與手寫的一致。

## [1.7.0] - 2026-10-16

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.7.0.md](docs/zh-TW/changelogs/1.7.0.md)

- **破壞性：** 前端不再參考 API client：`ClientInfo` 與端點儲存移到新套件 `Polhem.UI.ApiBridge`，表單檢視改透過
  `UIServices` 取得連接器與定義。
- **破壞性：** `Polhem.Api.Core` 的伺服端（dispatch、授權、存取控制）移到新套件 `Polhem.Api.Server`；wire 不變。
- **破壞性：** 移除 `FileHashValidator` 與 `IDisplayName`。
- `FormView` 與 `ListView` 不需要 Polhem 後端也能執行，依 host 提供的 schema、layout 與連接器運作。

## [1.6.0] - 2026-10-11

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.6.0.md](docs/zh-TW/changelogs/1.6.0.md)

- **破壞性：** `Polhem.Api.Client` 只有一個進入點 `PolhemApiClient`，由它擁有連線與已登入的身分，並發出連接器。
- **破壞性：** `ApiClientInfo` 與 ambient 的 `ApiSessionContext` 已移除，其設定改放在 `PolhemApiClient`、`ClientInfo` 與 `ApiSessionCredentials`。
- **破壞性：** Blazor Server 為每個 circuit 注入一個 `PolhemApiClient`，取代 `PolhemApiConnectorFactory`，`FormPage` 則以該 client 上已登入的身分呼叫。
- **破壞性：** 連接器以所屬 client 目前的登入身分呼叫，連線檢查不再送出 API 金鑰，`ClientInfo.ApplyLoginResult` 一律丟棄快取的定義。
- 從這一版起，1.x 的次版號可以包含破壞性變更（[ADR-052](maintainers/adr/adr-052-breaking-changes-in-1-x-minors.md)），引用套件時請使用不跨次版號的範圍，例如 `[1.6,1.7)`；wire 與 1.5.0 相同。
- 同一個行程可以呼叫多台伺服器，每個 `PolhemApiClient` 各自擁有端點、API 金鑰與身分。

## [1.5.0] - 2026-10-09

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.5.0.md](docs/zh-TW/changelogs/1.5.0.md)

- **破壞性：** 在 SQLite、MySQL 與 Oracle 上，in-process 的表單讀取以 FormSchema 宣告的型別回傳數值與布林欄，AutoIncrement 的值超過 `int.MaxValue` 時也會讓讀取失敗，與經過 wire 時原本的行為一致。
- 表單讀取不再捨去 SQLite decimal 的小數，其 JSON 回應也能被依欄位型別解碼每個 cell 的客戶端（例如 polhem-connector-js）解碼（[#99](https://github.com/polhem-dev/polhem/issues/99)）。
- `DbCommandSpec.ColumnTypes` 依欄名宣告 `DataTable` 命令的結果欄位要以哪個 CLR 型別建立。

## [1.4.0] - 2026-10-08

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.4.0.md](docs/zh-TW/changelogs/1.4.0.md)

- **破壞性：** 參考 Polhem 套件的專案需要 .NET SDK 10.0.400 以上，因為 `Polhem.Definition` 的分析器改以 Microsoft.CodeAnalysis 5.9 建置。
- **破壞性：** 移除改用 Polhem.JsonRpc 後已無用途的 `PayloadFormat`（`Polhem.Api.Core.Messages`）、`Gzip` 與 `JsonRpcException`。
- **破壞性：** `[TreeNode]` 與 `[TreeNodeIgnore]` 從 `Polhem.Core` 移到 `Polhem.Definition`，`DatabaseItem` 改以 `Id` 而非 `DbName` 為標籤。
- `ObjectTreeBuilder` 與 `ObjectTreeView` 從物件圖建出並顯示樹，支援命令與拖放排序。
- `PropertyGridControl` 與 `CollectionEditDialog` 依 ComponentModel 標註編輯物件，DefineEditor 現在改用它們與物件樹。
- 搭配 Avalonia 12.1 時，登入者的 culture 不再退回作業系統的設定。

## [1.3.1] - 2026-10-05

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.3.1.md](docs/zh-TW/changelogs/1.3.1.md)

- **破壞性：** Encoded 或 Encrypted 呼叫的回應沒有結果時（只有非 Polhem 的伺服端會這樣回應），`ApiConnector` 改擲出 `InvalidPayloadException`，不再是 `InvalidOperationException`。
- `ApiConnector` 改透過新套件 `Polhem.JsonRpc.Payload.Client` 的 `PayloadConnector` 封裝呼叫，需要 Polhem.JsonRpc 1.2.0 以上；線路格式與 1.3.0 相同。
- 文件說明共用 API 金鑰（`StaticApiEncryptionKeyProvider`）留下的缺口：攔截到的呼叫可以在另一個 session 重放。

## [1.3.0] - 2026-10-05

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.3.0.md](docs/zh-TW/changelogs/1.3.0.md)

- **破壞性（wire）：** Polhem 改建在 Polhem.JsonRpc 1.1 上，它把每個 Encrypted payload 綁定到方法與方向，並以請求的格式回應結果，所以伺服端與所有遠端用戶端（包括 polhem-connector-js 的建置）必須一起升級。
- **破壞性：** 套件需要 Polhem.JsonRpc 1.1.1 以上，伺服端旁邊有 `Polhem.JsonRpc.AspNetCore` 1.0 或其他以 `Polhem.JsonRpc.Server` 1.0 編譯的程式碼時無法啟動。
- **破壞性（wire）：** 開啟 `RequireFrame` 時，宣告 `ReplayProtection = UniqueSequence` 的方法（包括 `Save` 與 `Delete`）拒絕遠端的 Plain 與 Encoded 呼叫。
- **破壞性（wire）：** 沒有值可繫結的請求會在方法執行前以 `-32602 Invalid params` 回應。
- **破壞性（wire）：** 找不到定義時丟出新的 `DefinitionNotFoundException`，遠端呼叫端以使用者訊息（`-32099`）收到。
- 連線到遠端端點時不再於 ping 之前送 HTTP `HEAD` 請求。

## [1.2.0] - 2026-10-03

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.2.0.md](docs/zh-TW/changelogs/1.2.0.md)

- **破壞性（wire）：** 錯誤回應改為符合 JSON-RPC 2.0（內部錯誤為 -32603、回應不再帶 `method` 成員、格式錯誤的方法名稱回 `MethodNotFound`），因此 polhem-connector-js 等非 .NET 用戶端要與伺服器一起升級。
- **破壞性：** JSON-RPC 改建在 `Polhem.JsonRpc` 套件上：移除 `Polhem.Api.AspNetCore`、`ApiServiceController`、`IJsonRpcProvider`、`ApiServiceOptions` 與 `Polhem.Api.Core` 的 payload 型別，是 1.x 內第二次語意化版本例外（[ADR-049](maintainers/adr/adr-049-jsonrpc-packages-in-1-2.md)，英文）。
- **破壞性：** API key 或 `Authorization` header 被拒時回 HTTP 200 與 JSON-RPC 錯誤，不再回 401；`format` 未知的 payload 外殼會被拒絕。
- **破壞性：** in-process 呼叫與遠端呼叫一樣會序列化參數，被遮蔽的失敗與 API key 啟動檢查的 log 改記在新的 category。
- `AddPolhemPayload()`、`ApiClientInfo.PayloadOptions` 與 `PolhemPayload` 負責組出 payload 選項，`AddPolhemApiKeyGateCheck()` 為 HTTP host 加入 API key 啟動檢查。

## [1.1.0] - 2026-09-30

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.1.0.md](docs/zh-TW/changelogs/1.1.0.md)

- **破壞性：** `Polhem.Base` 改名為 `Polhem.Core`（套件 ID 與所有命名空間），是 1.x 內一次性的語意化版本例外（[ADR-048](maintainers/adr/adr-048-rename-base-to-core-in-1-1.md)，英文）。
- **破壞性：** 內建的 JSON-RPC 型別命名空間白名單改列 `Polhem.Core`，不再是 `Polhem.Base`。
- 使用者文件在 `docs/<lang>/` 下依主題分資料夾，以舊路徑連到文件的連結將無法開啟。
- 移除 `Web.Js.Demo` 範例；瀏覽器端改用 [polhem-connector-js](https://github.com/polhem-dev/polhem-connector-js)。

## [1.0.0] - 2026-09-28

詳細內容與遷移步驟：[docs/zh-TW/changelogs/1.0.0.md](docs/zh-TW/changelogs/1.0.0.md)

- **破壞性：** Polhem 以新名稱延續 Bee.NET 4.33.0：套件、命名空間、型別、CLI、analyzer 代號、MSBuild 屬性與其他所有 `Bee` 名稱都改為 `Polhem`，沒有相容層。
- **破壞性：** 首發前審查把公開型別改名、搬移、改為 sealed 或移除，用戶端 API 改為接收服務提供者與取消權杖。
- **破壞性：** 不再儲存存取權杖、舊的密碼雜湊格式不再通過驗證，因此既有 session 全部結束，舊雜湊的帳號需要重設密碼。
- **破壞性：** 伺服端更嚴格地檢查記錄範圍、請求本文與匿名呼叫，儲存時強制檢查必填欄位，未分頁的 `GetList` 只回傳一頁。
- **破壞性（wire）：** wire 改用 `Polhem.*` 型別名稱與調整後的合約，因此 Bee.NET 用戶端與 Polhem 伺服端無法互通。
- 內建文字以英文為基底並隨附依使用者文化切換的 `zh-TW` 翻譯，Avalonia head 可在 iOS、Android 與瀏覽器上執行。
