<!-- source: en/tutorials/README.md blob: 4ae3fd53c662f4a00cc7103447f5c9750778f0e8 -->
# 從零打造 Northwind

[English](../../en/tutorials/README.md) · [← 文件索引](../README.md)

> 一章一章打造一個小型訂單系統 Northwind。每一章結束時應用程式都能執行，每一章都在前一章之上多加幾個定義檔。

Polhem 依據定義產生表單的資料表、API 與畫面：定義是 XML 檔，說明表單有哪些欄位、如何儲存、如何排版。本系列從空資料夾開始，一個表單接著一個表單加上去，讓你看到每個定義檔的作用，以及框架如何運用它。

這個應用程式是以 MudBlazor 繪製的 Blazor Server 網站。後端跑在同一個行程裡，資料存在 SQLite 檔，同一個後端也透過 JSON-RPC 提供給其他用戶端。

## 章節

| 章節 | 你會做出 | 你會學到 |
|------|----------|----------|
| [1. 後端與第一個表單](01-backend-and-first-form.md) | 網站，以及 `Category` 表單 | 主機、定義資料夾、`FormSchema`、`TableSchema`、`FormLayout`、選單、資料庫指令、JSON-RPC 端點 |
| [2. 查詢挑選](02-lookups.md) | `Supplier` 與 `Product` | 關聯欄位與欄位對應：產品挑選它的供應商與類別，不寫程式 |
| [3. 主檔明細](03-master-detail.md) | `Customer`，以及含明細的 `Order` | 有明細資料表的表單，以及編輯明細的表格 |
| [4. 規則與第一個業務物件](04-rules-and-business-object.md) | 訂單的金額、總額與檢查，以及它的編號與狀態 | 表單結構描述中的計算欄位與規則、業務物件與它的儲存庫、會詢問伺服器的欄位變更 |
| [5. 權限](05-permissions.md) | 一位助理與一個唯讀帳號 | 權限模型、角色與授權，以及只提供角色允許內容的畫面 |
| [6. 多語系與公司客製化](06-languages-and-customization.md) | 繁體中文版的應用程式，以及一家公司自己的用語 | 選單與表單的語系資源、選項集、客製化層 |
| [7. 一個後端，兩個前端](07-front-ends.md) | 網站旁的桌面應用程式 | 網站的兩個前端、作為同一個後端之 JSON-RPC 用戶端的 Avalonia shell |
| [8. 部署](08-deployment.md) | 跑在容器裡、使用 PostgreSQL 的網站 | 容器映像、來自環境的主金鑰、放在映像之外的正式環境資料庫設定 |

## 開始之前

- **.NET SDK 10.0.400 以上。** Polhem 套件需要它的編譯器。
- **程式碼編輯器。** 任何一種都行；各章只會編輯檔案與執行 `dotnet` 指令。
- **curl 與 jq**，用在第 1 章與第 5 章從終端機呼叫 API 的步驟。這些步驟可以略過。
- **`sqlite3` 指令**，第 5 章用它把角色寫入資料庫。
- **附有 Compose 的 Docker**，用於第 8 章。

不需要資料庫伺服器：SQLite 是網站自己建立的檔案。

## 完整程式碼

每一章的完整程式碼都在 Polhem repo 的 [`samples/Tutorial`](../../../samples/Tutorial/README.zh-TW.md)，一章一個資料夾：`Step01` 是第 1 章結束時的應用程式，依此類推。每個資料夾都是完整的應用程式，而不是該章的異動，所以你可以從任一章開始，或拿來和自己的程式比對。

各章顯示的程式碼是在建置本網站時從那些檔案讀出來的，而 repo 的 CI 會建置那些專案，所以頁面上的程式碼不會和專案不同。
