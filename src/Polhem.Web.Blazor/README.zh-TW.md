# Polhem.Web.Blazor

> Polhem Blazor head 的共用層：元件與欄位編輯器基底、即時計算、外殼狀態與使用者內容。

[English](README.md)

應用程式不會單獨使用這個套件，而是參考一個宿主套件（例如 [`Polhem.Web.Blazor.Server`](../Polhem.Web.Blazor.Server/README.zh-TW.md)），由它帶入本套件。拆分的理由見 [ADR-059](../../maintainers/adr/adr-059-blazor-shared-layer.md)。

## 內容

元件基底（名稱以 `Base` 結尾的型別）之所以公開，是因為 `.Mud` 與 `.Fluent` 的元件繼承它們。除了參數之外，它們的成員只供這兩個
套件使用（ADR-059 決策 4）：應用程式使用的是元件，不是基底。新的欄位編輯器是例外，繼承 `FieldEditorBase`。以下列出主要型別，並非所有基底。

- `FormLiveComputation`（`Polhem.Web.Blazor.DataObjects`）。元件綁定的是各 head 共用、位於
  [`Polhem.UI.Core`](../Polhem.UI.Core/README.zh-TW.md) 的 `FormDataObject`。
- `FieldEditorBase` 與 `FormScope`（`Polhem.Web.Blazor.Controls.Editors`），所有欄位編輯器的基底，實作 `Polhem.UI.Core.Editing`
  的 `IFieldEditor`。
- `TextEditorBase`、`NumericEditorBase`、`CheckEditorBase`、`DropDownEditorBase`、`DateEditorBase`、`TimeEditorBase` 與 `DateTimeEditorBase`，各類編輯器的取值與提交規則；markup 由 UI 套件提供。
- `ButtonEditorBase`、`LookupPanelBase` 與 `LookupDialogBase`（`Polhem.Web.Blazor.Controls.Editors`），查詢流程。
- `RowEditPanelBase`，編輯表單的工作階段。
- `FormPageBase`（`Polhem.Web.Blazor.Components`），表單頁的狀態與命令。
- `FormLayoutPresenterBase`（`Polhem.Web.Blazor.Controls`），依 `FormLayout` 呈現紀錄的規則。
- `RelatedRecordDialogBase`、`LoginPanelBase` 與 `CompactViewportObserver`（`Polhem.Web.Blazor.Components`）。
- `PolhemShellOptions`、`PolhemShellHome`、`PolhemShellSignInLinks`、`ShellLayoutBase`、`ShellNavMenuBase`、`ShellSignInBase`、`ShellOperatorSignInBase`、`ShellOperatorConsoleBase` 與其頁面、對話框的基底、`PolhemShellOperatorHome` 與 `PolhemShellLanguage`（`Polhem.Web.Blazor.Shell`），外殼的狀態；語系切換由宿主套件提供。
- `GridControlBase` 與 `GridEditorHost`（`Polhem.Web.Blazor.Controls`），Grid 的狀態與命令，以及讓 Grid 只開一個編輯器；
  編輯模型是 `Polhem.UI.Core.Editing` 的 `GridEditMode`。
- `BlazorUserContext`（`Polhem.Web.Blazor.Identity`），單一 scope 內已登入使用者的內容。

## 資料物件與使用者脈絡

- `BlazorUserContext` -- 單一 circuit 的登入使用者、公司與能力。host 以 `ApplyLoginResult` 記錄登入、以 `SignOut`
  登出，讓 context 與 client 保持一致。`SignOut` 不會呼叫伺服器：要結束伺服器上的 session，先呼叫 `Client.System.LogoutAsync`。透過 client 登入卻沒有記錄結果的話，context 沒有能力快照，頁面會把使用者視為不受限。
  部署維運人員的登入以 `ApplyOperatorLoginResult` 記錄：它設定 `IsOperator`、公司留空，並記錄空的能力快照，所以表單頁面一律拒絕。
- `FormDataObject`（`Polhem.UI.Core.DataObjects`）-- 頁面以 circuit 的 client 所建立的連接器，以及 circuit 自己的時區
  （`Client.Session.Credentials.UserTimeZoneId`）建構它，新資料列的日期預設值依此決定。自訂頁面也照做；不可傳整個
  process 共用的時區。
- `FormLiveComputation` -- 重算表單的計算欄位並評估新資料列的預設值運算式，規則與 Avalonia 端相同（兩端共用
  `Polhem.UI.Core` 的引擎）。自訂頁面訂閱 `FieldValueChanged` 並呼叫 `Recompute`；時區要傳 circuit 自己的，
  不可用整個 process 共用的。

## 維運登入頁

部署維運人員在專屬的頁面登入，而不是一般登入頁；一般登入頁不提供連往它的連結。網址為
`PolhemShellOperatorHome.Route`（`/operator/sign-in`）時，外殼版面顯示維運登入（帳號與密碼，沒有公司欄位）；維運人員登入後
改為顯示維運主控台：公司與集團的總公司（部署服務多個租戶時則有租戶頁）、API key、所有公司的登入與異常紀錄，以及維運人員自己的密碼。主控台不能開表單，也沒有公司選單。host
只要加一個使用該路由、呈現 `PolhemShellOperatorHome` 的頁面即可啟用：

```razor
@attribute [Route(PolhemShellOperatorHome.Route)]
<PolhemShellOperatorHome />
```

伺服端只接受以加密 payload 送出的主控台呼叫，而在瀏覽器內執行的用戶端（WebAssembly）無法送出，所以在那裡頁面會直接說明，
不提供登入；請改用 Blazor Server 版或桌面的 Avalonia 殼層。

## 相依限制

本套件不參考任何 UI 框架或 ASP.NET Core 宿主，因此可以在 WebAssembly 載入。由 `POLHEM9001` 把關。

它參考 `Polhem.Api.Client`、`Polhem.Expressions` 與 [`Polhem.UI.Core`](../Polhem.UI.Core/README.zh-TW.md)；後者提供各 head
共用的表單值規則（`FormValueBinding`、元素能力解析器）以及其他合約與規則。它的行程層級部分不可使用：Blazor
Server 網站在同一行程服務多位使用者，因此 Blazor 套件不得使用 `UIServices`，也不得參考 `Polhem.UI.ApiBridge`，兩者都在
每個行程只持有一位使用者。`UIServicesUsageGateTests`（`tests/Polhem.Web.Blazor.Server.UnitTests`）會讀取本套件、Server 宿主與
兩個 UI 套件的參考，違反時測試失敗。WebAssembly 宿主不在這項掃描內：`POLHEM9001` 讓它無法參考 `Polhem.UI.ApiBridge`，但沒有任何
機制檢查它是否使用 `UIServices`。見 [ADR-054](../../maintainers/adr/adr-054-front-end-decoupled-from-api-client.md)。

## 授權

MIT
