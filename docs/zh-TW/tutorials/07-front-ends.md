<!-- source: en/tutorials/07-front-ends.md blob: c110e58635b200add288f3e78176fc54cc0f1b10 -->
# 一個後端，兩個前端

[English](../../en/tutorials/07-front-ends.md)

約 30 分鐘 · 完整程式碼：[`samples/Tutorial/Step07`](../../../samples/Tutorial/Step07/) 與
[`samples/Tutorial/Step07.Desktop`](../../../samples/Tutorial/Step07.Desktop/)

> 在同一個後端前面放一個桌面應用程式。網站保留它的 Blazor 畫面；第二個專案是 Avalonia 桌面用戶端，透過 JSON-RPC 登入，並從同一份定義畫出同樣的表單。兩個前端都沒有自己的表單。

接續[第 6 章](06-languages-and-customization.md)的專案。若想從這裡開始，請複製 `samples/Tutorial/Step06`，並依該章的說明設定。

## 1. 網站原本就是什麼

從第 1 章起，網站就有兩個前端：

| 前端 | 連到後端的方式 | 在 `Program.cs` 由誰設定 |
|------|---------------|--------------------------|
| 以 MudBlazor 繪製的 Blazor 畫面 | 在同一個行程裡 | `AddPolhemBlazor(options => options.UseLocalProvider())`、`AddPolhemShell` 與 `AddPolhemMud` |
| 其他任何用戶端 | 透過 `/api` 的 JSON-RPC | `AddJsonRpcServer` 與 `MapJsonRpc("/api")` |

`call-api.sh` 用的就是第二列。桌面應用程式只是 `/api` 的另一個用戶端：它從伺服器讀取定義，所以你定義的表單、選單、語言與權限，不必修改網站就能到達它。

## 2. 建立桌面專案

把它建立在網站資料夾的旁邊，而不是裡面：放在網站資料夾裡的專案會被編譯進網站。

```bash
cd ..
dotnet new console -o Northwind.Desktop
cd Northwind.Desktop
dotnet add package Polhem.UI.Avalonia.Shell
dotnet add package Avalonia.Desktop
dotnet add package Avalonia.Fonts.Inter
```

| 套件 | 提供什麼 |
|------|---------|
| `Polhem.UI.Avalonia.Shell` | 現成的桌面前端：連線、登入，以及伺服器選單上的表單，以 Avalonia 繪製 |
| `Avalonia.Desktop` | 在 Windows、macOS 與 Linux 上執行 Avalonia |
| `Avalonia.Fonts.Inter` | 視窗繪製所用的字型。shell 不附字型，由應用程式自行選擇 |

在 `Northwind.Desktop.csproj` 裡，把 `<OutputType>Exe</OutputType>` 改成 `<OutputType>WinExe</OutputType>`，Windows 才不會在應用程式旁多開一個主控台視窗。

本章的範例是 `samples/Tutorial/Step07.Desktop`；它和網站一樣，參考的是 repo 裡的 Polhem 專案而不是套件。

## 3. 撰寫應用程式

整個應用程式就是一個衍生自 shell、提供選項的類別。建立 `NorthwindApp.cs`：

[NorthwindApp.cs](../../../samples/Tutorial/Step07.Desktop/NorthwindApp.cs#app "snippet")

- `DefaultEndpoint` 是網站的 JSON-RPC 位址，`DefaultApiKey` 是 `X-Api-Key` 標頭的值，和 `call-api.sh` 一樣。
- `DefaultCompanyId` 與 `DefaultUserId` 會填入登入畫面。只有一家公司的部署可以設定
  `HideCompanyField`，登入畫面就一律登入 `DefaultCompanyId`。

端點與 API 金鑰只是第一次執行時的預設值。應用程式會記住上次使用的值，存放在使用者設定檔裡以應用程式命名的資料夾，下次執行時提供這些值。

取代 `Program.cs`：

[Program.cs](../../../samples/Tutorial/Step07.Desktop/Program.cs#main "snippet")

## 4. 兩個一起執行

在網站的資料夾啟動網站，再在桌面應用程式自己的資料夾啟動它：

```bash
dotnet run
```

桌面應用程式會開在連線畫面。選擇 **Connect**：它會呼叫網站，網站回應後就進入登入畫面。以 `admin` 登入 `northwind`。第 1 章的選單會出現，每張表單都在分頁裡以清單開啟，後面是記錄表單。

兩個前端透過同一個後端操作同一個資料庫。在瀏覽器裡儲存一個類別，再在桌面應用程式開啟 **Categories**：它就在那裡。第 4 章的規則與第 5 章的權限都由後端檢查，所以兩邊都成立。以 `viewer` 登入時，不論由哪個前端送出，刪除都會被拒絕。

連線與登入畫面都有語言切換，和網站的登入畫面一樣；表單則依循第 6 章的語系資源。

## 你完成了什麼

一個後端上的兩個前端，而且沒有任何表單寫了兩次。網站在瀏覽器裡以 Blazor 繪製定義；桌面應用程式在視窗裡以 Avalonia 繪製定義。新的表單、翻譯過的標題或改變的權限，都從伺服器同時到達兩邊。

下一章讓網站離開開發環境：容器映像、從環境取得的主金鑰，以及正式環境的資料庫。
