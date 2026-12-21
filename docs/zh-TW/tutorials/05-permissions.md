<!-- source: en/tutorials/05-permissions.md blob: bcbffaa4ac00f9f4ba8ed437628837b709afc6e7 -->
# 權限：助理與唯讀帳號

[English](../../en/tutorials/05-permissions.md)

約 30 分鐘 · 完整程式碼：[`samples/Tutorial/Step05`](../../../samples/Tutorial/Step05/)

> 為應用程式再加兩位使用者：一位輸入訂單、但基本資料只能讀取的助理，以及一位只能讀取的檢視者。表單會分組成權限模型，每位使用者各有一個角色，畫面也只提供角色允許的命令。

接續[第 4 章](04-rules-and-business-object.md)的專案。若想從這裡開始，請複製 `samples/Tutorial/Step04`，再依[第 1 章](01-backend-and-first-form.md)的說明執行它的 `db upgrade` 與 `db seed-admin` 指令。

第 3 節需要 `sqlite3` 指令。macOS 與多數 Linux 發行版都已內建；Windows 請到 <https://sqlite.org/download.html> 下載命令列工具。

## 權限如何運作

對表單的每一次呼叫，都要對照三個地方：

| 位置 | 說明 |
|------|------|
| `ProgramSettings.xml` | 表單提供哪些動作（`Actions`，第 1 章） |
| `PermissionModels.xml` | 表單屬於哪個權限模型，以及模型能授予哪些動作 |
| 公司資料庫的角色資料表 | 每個角色在每個模型上持有哪些動作，以及哪些使用者擁有這個角色 |

只有表單提供該動作、且呼叫者的某個角色在表單所屬模型上持有該動作時，呼叫才會通過。到目前為止，每張表單都自成一個以表單命名的模型，`admin` 則透過 `Administrator` 角色持有所有動作。權限模型讓你一次授權一組表單。

## 1. 把表單分組成模型

第一次執行時寫入的 `Define/PermissionModels.xml` 裡，有框架自己表單的模型。在它的 `Models` 加入兩個模型，一個給基本資料、一個給訂單：

[Define/PermissionModels.xml](../../../samples/Tutorial/Step05/Define/PermissionModels.xml#models "snippet")

- `Members` 以 `ProgramSettings.xml` 裡的名稱列出模型的表單。一張表單只屬於一個模型。
- `Rules` 列出模型能授予的動作，必須涵蓋每個成員的 `Actions`；表單提供了模型無法授予的動作時會被拒絕，網站啟動時也會發出警告。

表單換到了新的模型，所以 `admin` 需要新模型的授權。再執行一次 seed：

```bash
dotnet run -- db seed-admin --company northwind
```

它會為 `Administrator` 角色補上 `MasterData` 與 `Sales` 的授權。舊的每張表單各自一個模型的授權仍然留著，只是不再有表單使用它們。

## 2. 加入使用者

`db seed-admin` 也能建立其他使用者。把讓使用者成為管理員的部分關掉：

```bash
dotnet run -- db seed-admin --company northwind --user clerk --name Clerk --no-admin-role --no-deployment-admin
dotnet run -- db seed-admin --company northwind --user viewer --name Viewer --no-admin-role --no-deployment-admin
```

每個指令都會以它詢問的密碼建立使用者，並讓使用者進入公司 `northwind`。`--no-admin-role` 讓使用者不擁有 `Administrator` 角色，`--no-deployment-admin` 則讓使用者無法管理部署。他們可以登入，但還沒有任何角色，所以每張表單都會拒絕他們。

## 3. 給他們角色

角色存在公司資料庫的三張資料表：`st_role` 定義角色，`st_role_grant` 列出角色在每個模型上持有的動作，`st_user_role` 把角色指派給使用者。框架目前還沒有管理它們的畫面，所以這一章用 SQL 寫入。在專案資料夾建立 `roles.sql`：

[roles.sql](../../../samples/Tutorial/Step05/roles.sql#roles "snippet")

[roles.sql](../../../samples/Tutorial/Step05/roles.sql#grants "snippet")

[roles.sql](../../../samples/Tutorial/Step05/roles.sql#assignments "snippet")

- 每一列都以 `sys_company_id` 標出所屬公司。沒有標出的資料列不屬於任何公司，會被忽略。
- 使用者角色以帳號的 row id（`st_user.sys_rowid`）指向帳號，所以指派時從 `st_user` 讀出它。本教學把 common 與 company
  的資料表放在同一個資料庫，所以一個陳述式就能完成。
- 一筆授權是一個模型上的一個動作。助理讀取基本資料，並新增、讀取與更新訂單；檢視者兩者都只能讀取。除了 `admin`，沒有人能刪除。
- `scope` 表示動作涵蓋哪些記錄。`1` 是公司的所有記錄；其他選項（例如使用者自己的記錄或所屬部門的記錄）見[權限指南](../security/permission-authorization.md#scope-策略)。

網站會把每家公司的角色存在記憶體裡，所以請在網站停止時執行這個指令碼，再啟動網站：

```bash
sqlite3 northwind.db < roles.sql
dotnet run
```

## 4. 試試看

以 `viewer` 登入。每張表單都能開啟，但清單只提供 **View** 與 **Query**：畫面會略去角色無法使用的命令。登出後以 `clerk` 登入。基本資料仍是唯讀，**Orders** 則提供 **New** 與 **Edit**，但沒有 **Delete**。

隱藏按鈕只是方便使用；真正拒絕的是後端。以檢視者的身分直接呼叫它：

[call-api.sh](../../../samples/Tutorial/Step05/call-api.sh#calls "snippet")

```bash
POLHEM_USER_PASSWORD='<檢視者的密碼>' ./call-api.sh viewer
```

清單會回來，刪除則被拒絕，錯誤代碼是 `-32004`，訊息會指出模型與動作。以 `admin` 執行時刪除會通過，但不會刪掉任何東西，因為沒有類別使用那個 id。

## 你完成了什麼

三位使用者與三個角色、兩個把表單分組的權限模型，以及只提供各使用者角色所允許內容的畫面。規則寫在定義與資料庫裡，不在程式碼裡。

下一章翻譯畫面，並讓一家公司改變它看到的名稱，而不影響其他公司。
