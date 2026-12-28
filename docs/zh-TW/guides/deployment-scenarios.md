<!-- source: en/guides/deployment-scenarios.md blob: 8224998cada049fe9ae0d24f767067868ff7b6a3 -->
# 部署情境：公司、資料庫與帳號

[English](../../en/guides/deployment-scenarios.md) · [← 文件索引](../README.md)

> 各公司是否組成集團、是否共用公司資料庫：如何選擇，以及要設定什麼

---

## 目錄

1. [四種情境](#1-四種情境)
2. [如何選擇](#2-如何選擇)
3. [開始之前](#3-開始之前)
4. [集團共用一個資料庫](#4-集團共用一個資料庫)
5. [集團的公司各有資料庫](#5-集團的公司各有資料庫)
6. [單一公司使用專屬資料庫](#6-單一公司使用專屬資料庫)
7. [互不相關的公司共用資料庫](#7-互不相關的公司共用資料庫)

---

## 1. 四種情境

每個帳號都屬於一家公司，存放在那家公司的資料庫。其餘由兩個問題決定：各公司是否組成**集團**，讓總公司的人員用同一個帳號
進入其他公司工作；以及各公司是否**共用公司資料庫**。

![四種情境。集團共用一個公司資料庫時，總公司的帳號與授權紀錄都在該資料庫，使用者可進入公司 a 與 b。集團的公司各有資料庫時，帳號與授權在總公司的資料庫，a 與 b 的資料庫存放不含密碼的副本。單一公司使用專屬資料庫時，有自己的帳號，沒有授權紀錄。互不相關的公司共用資料庫時，各有自己的帳號，也看不到對方的帳號。](images/deployment-scenarios.svg)

| 情境 | 誰能登入某家公司 | 帳號存放位置 |
|------|------------------|--------------|
| 集團，共用一個資料庫 | 該公司自己的帳號，以及總公司允許進入的帳號 | 共用的資料庫 |
| 集團，各公司有自己的資料庫 | 該公司自己的帳號，以及總公司允許進入的帳號 | 帳號所屬公司的資料庫；其他資料庫存放不含密碼的副本 |
| 單一公司，專屬資料庫 | 該公司自己的帳號 | 該公司的資料庫 |
| 互不相關的公司，共用一個資料庫 | 該公司自己的帳號 | 共用的資料庫，各公司看不到其他公司的帳號 |

登入時輸入公司代號、使用者代號與密碼。一個 session 屬於一家公司；要到另一家公司工作，就登入那家公司。

本頁說明的是以 Polhem 保存的密碼登入的帳號。

## 2. 如何選擇

**這些公司屬於誰？** 每家公司都屬於一個**租戶**，租戶之間完全不互通。請先以設定 `IsMultiTenant` 決定這一點：

| 部署方式 | `IsMultiTenant` | 租戶 |
|----------|-----------------|------|
| 自架：組織為自己的公司執行 Polhem | `false`（預設） | 一個，畫面上不會出現 |
| 代管：服務多個客戶 | `true` | 每個客戶一個 |

**是否為集團？** 有總公司的租戶就是集團。代管的部署由各客戶自行決定：有些租戶是集團，有些不是。

總公司的人員要到其他公司工作時，選擇集團。各公司都只有自己的使用者時，即使同屬一個業主，也不需要集團。

**共用資料庫，還是各有一個？** 兩種做法下，公司都只看得到自己的資料列，定義也相同。

| | 共用 | 各公司一個 |
|---|---|---|
| 區隔方式 | 每列資料上的公司代號 | 資料庫 |
| 備份與還原 | 所有公司一起 | 各公司分開 |
| 新增公司 | 不需要新的資料庫 | 需要新的資料庫 |
| 集團的總公司資料庫無法使用時 | 沒有人能登入，因為大家都用這個資料庫 | 其他公司自己的帳號可以登入，獲准進入的帳號不行 |

同一個部署可以混用兩者，例如試用客戶共用一個資料庫，其他客戶各有自己的。公司使用哪個資料庫記錄在公司資料上，所以日後可以搬移；
搬移時資料也要一起搬。

## 3. 開始之前

以下各情境都假設主機以 `AddPolhemFramework` 建立，並且會執行
[`db` 指令](../database/database-settings-guide.md#7-初始化新部署)。公司名稱與代號都是範例。在 `DatabaseSettings.xml` 中，
為每個 `CategoryId` 為 `company` 的 `DatabaseItem` 指定 `Id`；以下步驟以 `--company-database` 指名它。這個檔案的說明見
[DatabaseSettings 指引](../database/database-settings-guide.md)。

`db seed-admin` 會建立公司、它的第一位使用者與管理員角色。密碼由提示輸入，或讀取 `POLHEM_ADMIN_PASSWORD`。
之後的公司也可以在維運主控台新增；租戶與總公司也在那裡管理。

## 4. 集團共用一個資料庫

1. 設定資料庫，`company` 類別只有一個 `DatabaseItem`，這裡的代號是 `company`。
2. 部署服務多個客戶時，設定 `IsMultiTenant`：見[租戶與公司集團](../database/database-settings-guide.md#56-租戶與公司集團)。
3. 建立資料表與公司，並以 `--head-company` 指定總公司：

   ```bash
   dotnet run -- db create
   dotnet run -- db upgrade
   dotnet run -- db seed-admin --company hq --company-database company --head-company
   dotnet run -- db seed-admin --company a --company-database company
   ```

   `IsMultiTenant` 為 `true` 時，每次都要加上客戶的租戶，例如 `--tenant acme`；租戶不存在時會建立。

4. 啟動主機。登入 `hq`，開啟 `User` 表單，用**可進入的公司**讓帳號進入另一家公司。
5. 以 `a` 自己的管理員登入 `a`，在 `Role` 表單指派角色給這些帳號。指派之前，它們可以登入但不能做任何事。

總公司的使用者代號若與某家公司自己的使用者代號相同，就不能進入那家公司。`db seed-admin` 建立的第一位使用者預設都叫 `admin`，
所以要讓總公司的管理員進入其他公司時，請以 `--user` 為它取另一個名稱。

步驟 4 與 5 的說明見[讓總公司的帳號進入其他公司](../security/permission-authorization.md#讓總公司的帳號進入其他公司)。

[Northwind](../../../apps/Polhem.Northwind/README.zh-TW.md) 就是這種情境：`northwind` 是總公司，`nwasia` 與它共用資料庫。

## 5. 集團的公司各有資料庫

步驟與[第 4 節](#4-集團共用一個資料庫)相同，但每家公司各有一個 `company` 類別的 `DatabaseItem`：

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company hq --company-database company_hq --head-company
dotnet run -- db seed-admin --company a --company-database company_a
```

之後的差異：

- 允許帳號進入某家公司時，框架會在該公司的資料庫寫入帳號的副本，讓該公司的資料能顯示人員姓名。你不需要維護它。
- 把公司搬到另一個資料庫，或從備份還原資料庫之後，執行 `db rebuild-group-accounts`。
- 總公司的資料庫必須保持可用：無法使用時，總公司允許進入其他公司的帳號不能登入。

各資料庫存放什麼，以及把公司搬出共用資料庫之前要做什麼，見[租戶與公司集團](../database/database-settings-guide.md#56-租戶與公司集團)。

## 6. 單一公司使用專屬資料庫

不要指定總公司；公司預設不屬於任何集團。

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company acme
```

`company` 類別只有一個 `DatabaseItem` 時，可以省略 `--company-database`。帳號在該公司的 `User` 表單新增。

要讓同一個部署再服務另一家互不相關的公司，先把 `IsMultiTenant` 設為 `true`，與[第 7 節](#7-互不相關的公司共用資料庫)相同。接著新增
`DatabaseItem`，執行 `db create` 與 `db upgrade`，再執行帶 `--company-database` 與 `--tenant` 的 `db seed-admin`，
或在維運主控台新增租戶與公司。原本的公司留在租戶
`default`，維運人員可以為它改名。

## 7. 互不相關的公司共用資料庫

把 `IsMultiTenant` 設為 `true`，並為各公司指定同一個 `--company-database` 與各自的租戶：

```bash
dotnet run -- db create
dotnet run -- db upgrade
dotnet run -- db seed-admin --company x --company-database company --tenant x
dotnet run -- db seed-admin --company y --company-database company --tenant y
```

- 客戶之間以租戶區隔：一個租戶的帳號永遠不能進入另一個租戶的公司。有多家公司的客戶，把公司放在同一個租戶；這個租戶可以是集團，
  做法與[第 4 節](#4-集團共用一個資料庫)相同。
- 兩家公司都可以有使用者 `admin`：使用者代號只在公司內唯一。
- `company` 表單的每張資料表都需要公司欄位，手寫的 SQL 也必須指定公司。見
  [多家公司共用公司資料庫](../database/database-settings-guide.md#55-多家公司共用公司資料庫)。
- 已經存放一家公司資料的資料庫，要在執行過 `db upgrade`、每列資料都帶有該公司代號之後，才能共用。請在加入第二家公司之前執行：
  有兩家公司時，`db upgrade` 無法判斷沒有標記的資料列屬於誰。

---

## 相關文件

- [DatabaseSettings 與 DbCategorySettings 指引](../database/database-settings-guide.md)：設定與 `db` 指令
- [權限與授權指南](../security/permission-authorization.md)：帳號、角色與進入其他公司的權限
- [租戶客製化](../definitions/customization.md)：讓某家公司有不同的標題與版面
- [ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md) 與
  [ADR-062](../../../maintainers/adr/adr-062-row-level-tenancy.md)（英文）：帳號為何屬於公司，以及資料列如何區隔
