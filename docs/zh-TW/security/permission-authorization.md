<!-- source: en/security/permission-authorization.md blob: 3ff5cd8c99832aa1c38de97ba927b76d126736d6 -->
# 權限與授權指南

[English](../../en/security/permission-authorization.md) · [← 文件索引](../README.md)

Polhem 的權限分為**三個維度**，套用於**兩個把關點**——**後端**是權威安全邊界；**前端**把 UI 元素降級為 UX 輔助（永不作為安全邊界）：

| 維度 | 問題 | 後端 | 前端 |
|------|------|------|------|
| **動作權限（Action）** | 能不能對該 model 做這個*動作*？ | ✅ 權威 gate — `Can(model, action)` | ✅ 工具列命令／按鈕狀態 |
| **列權限（Record / row）** | 能對*哪些列*做？ | ✅ 權威 scope 過濾 + 寫入 re-query | — |
| **欄權限（Field / column）** | 能不能*檢視*／*編輯*這個敏感欄？ | — *（後端未遮罩）* | ✅ 隱藏（無 `Read`）／唯讀（無 `Update`） |

**動作維度在*兩個*把關點都套用**：後端在方法層 enforce（真正的邊界），前端則把它反映成命令／按鈕狀態，讓使用者不會被提供他做不到的動作。**列權限僅在後端**。**欄權限僅在前端**——是 UX 輔助、非資料邊界（見[第 10 節](#10-在-host-app-啟用-capabilityopt-in)警語）。

兩個後端維度所查的權限資料 —— 角色、授權、部門樹與 session 的身分 —— 在請求時都來自記憶體快照（只有載入快取、登入、改配置時才為此讀 DB）。寫入時的 record scope 檢查仍會查詢資料列本身，見第 5 節。授權與 `ApiAccessControlAttribute`（管加密等級與是否需登入）**正交**。設計理由見 [ADR-019](../../../maintainers/adr/adr-019-permission-authorization-model.md)。

三個維度全部**以公司為範圍**。屬於整個部署、不屬於任何公司的資產 —— API 金鑰，以及部署端日後新增的其他項目 —— 由另一條平行判定管轄，見**第三部分**。

---

# 第一部分 — 後端 enforcement（動作 + 列）

動作與列兩個維度是權威把關。兩者的權限資料皆取自記憶體快照，且與表單解耦。

## 1. 定義權限模型

**權限模型**是角色一起被授權的一組功能（如 `PurchaseOrder`），刻意與表單 `progId` 區別。所有 model 集中於單一 registry（`PermissionModels`，`DefineType.PermissionModels`）。每個 model 宣告它能授予的動作與各動作預設的 record-scope 策略，並列出屬於它的功能：

```xml
<PermissionModels>
  <Models>
    <PermissionModel ModelId="PurchaseOrder" DisplayName="採購單">
      <Rules>
        <PermissionRule Action="Read"   Scope="DeptAndSub" />
        <PermissionRule Action="Update" Scope="Own" />
        <PermissionRule Action="Delete" Scope="Own" />
        <PermissionRule Action="Create" Scope="All" />
        <!-- Print / Export 省略 Scope → 繼承 model 的 Read scope -->
      </Rules>
      <Members>
        <PermissionModelMember ProgId="PO001" />
        <PermissionModelMember ProgId="PO002" />
        <PermissionModelMember ProgId="PO009" />
      </Members>
    </PermissionModel>
  </Models>
</PermissionModels>
```

- `ModelId` 為業務實體 PascalCase。**一個 model 可包含多個功能**（`PO001` 建立、`PO002` 查詢、`PO009` 報表都是 `PurchaseOrder` 的成員）——授一次三功能一起生效。一個功能只屬於一個 model。
- model 的 `Rules` 是它能授予的動作，必須涵蓋每個成員提供的動作（第 2 節）。
- model 不綁資料表也不綁欄。scope 策略保持純語意，具體欄位由 FormSchema 提供（第 2 節）。
- 公司可以在自己的資料庫保存自己的 model（`st_permission_model`、`st_permission_model_rule`、`st_permission_model_member`）。公司 model 會取代同 id 的定義 model，而且它的成員優先於定義的成員，所以公司不必等新版本就能重新分組自己的功能。
- 公司在框架的 `PermissionModel` 表單（`PermissionModelBusinessObject`）維護自己的 model：model 本身、它可授與的動作，以及它涵蓋的功能。儲存時會檢查每個成員都是 `ProgramSettings` 登記的功能、公司的其他 model 沒有列出它，以及動作涵蓋每個成員提供的動作；已儲存 model 的 id 不能變更，因為授權以 id 指向它。新的 model 立即生效：本程序如此，其他程序則經由 cache-notify 資料表生效。這張表單是它自己的 `PermissionModel` model 唯一的成員，所以要先把該 model 授予某個角色，才有人能開啟它。

### 選擇粒度

model 是授權給角色的單位，所以它的大小決定權限能分得多細。粒度由開發者決定：

- **一個表單一個 model**（`ModelId` 與表單的 `ProgId` 相同）：每個表單各自授權。
- **多個表單共用一個 model**：授權一次全部涵蓋，之後再加進這個 model 的表單，也會被既有的授權涵蓋。同一個 model 底下的表單無法分別授權。

拿不準時，選一個表單一個 model；沒有任何 model 列出的表單本來就會有自己的 model（第 2 節）。授權以 model id 存在每家公司的 `st_role_grant`（第 3 節）：把表單移到另一個 model，適用於它的授權會立即改變；拆開一個 model 或合併兩個，則得把各公司資料庫裡既有的授權搬到新的 model id。只有呈現同一個業務實體、而且每個角色都該一起取得的表單，才共用一個 model。

model 不一定屬於某個表單：欄位的敏感分類（第 7 節）就是沒有任何表單宣告的 model。

## 2. 登記功能並標記範圍欄位

部署提供的每個功能都要登記在 `ProgramSettings`，並宣告它提供的動作：

```xml
<ProgramSettings>
  <Items>
    <ProgramItem ProgId="PO001" DisplayName="採購單" Actions="Create Read Update Delete" />
  </Items>
</ProgramSettings>
```

呼叫表單 business object 時，以下三項都成立才放行：

1. 功能提供這個動作（它的 `ProgramItem.Actions`）。
2. 功能所屬的 model 能授予這個動作（它的 `Rules`），而且能授予功能提供的其他每個動作。功能提供了 model 沒有的動作時，整個功能都會被拒絕，所以要擴充 model，或把功能移到有這個動作的 model。
3. 呼叫者的某個角色持有這個 model 上這個動作的授權（第 3 節）。

功能依以下順序找到它的 model：列出它的公司 model、列出它的定義 model、id 與它的 ProgId 相同的 model，都沒有時是 id 為 ProgId 的**隱含 model**。隱含 model 能授予它的功能提供的動作，授權方式和其他 model 一樣。`ProgramSettings` 沒有登記的 ProgId 什麼都不提供，所以每次呼叫都會被拒絕；已登記但沒有宣告 `Actions` 的功能也一樣。以 `AddPolhemFramework` 建立的宿主會在啟動時記錄警告，列出因上述原因被拒絕的已存表單。

FormSchema 標記**主表**哪個欄是擁有者 / 部門：

```xml
<FormSchema ProgId="PO001" ...>
  <Tables>
    <FormTable TableName="PO001" ...>
      <Fields>
        <FormField FieldName="buyer_rowid" Caption="採購員" ScopeRole="Owner" />
        <FormField FieldName="dept_rowid"  Caption="部門"   ScopeRole="Dept" />
        <!-- ... 其他欄位 ... -->
      </Fields>
    </FormTable>
  </Tables>
</FormSchema>
```

規則：

- `ScopeRole` **僅限主表**。明細表標 `ScopeRole` 會被 `PermissionBindingValidator` 檢出（見[定義驗證](#定義驗證由宿主呼叫)）——record scope 由主檔決定、明細隨之。
- **可標記多個 `Owner` / `Dept` 欄**——每個標記欄各貢獻一個 OR 分支。例如調職單同時標**調出部門**（`from_dept`）與**調入部門**（`to_dept`），讓*兩邊*部門主管都看得到這筆。
- 每張表單都受保護：沒有不屬於任何 model 的表單，也沒有跳過檢查的設定。

## 3. 授權角色

角色、授權、指派存於各**company 資料庫**（`st_` 框架表，公司內配置）。多家公司可以共用一個 company 資料庫，
所以每一列都在 `sys_company_id` 記錄它屬於哪家公司，值為小寫儲存的公司代號；框架只讀取 session 所屬公司的資料列：

| 表 | 欄位 | 意義 |
|----|------|------|
| `st_role` | `sys_company_id`, `sys_id`, `sys_name` | 角色（指派的打包單位） |
| `st_role_grant` | `sys_company_id`, `role_id`, `model_id`, `action`, `scope` | 角色對某 model 某 action 的授權 + 其 record scope |
| `st_user_role` | `sys_company_id`, `user_rowid`, `role_id` | user ↔ role 指派（`user_rowid` 即 `st_user.sys_rowid`） |

寫入時沒有 `sys_company_id` 的資料列不屬於任何公司，框架不會讀取它：該授權不會生效，也沒有錯誤訊息告訴你。之後執行
`db upgrade` 會找出這類資料列：只有一家公司使用的資料庫，會把它們指派給那家公司，授權從此生效；多家公司共用的資料庫，
則會列出它們，留給你自行指派。

`st_role_grant` 是 **per-action**：有列即為層一授權；其 `scope`（`ScopeStrategy`）驅動層二。這正是「某角色看得到整個部門、卻只能改自己的」之所以可能。

```sql
-- 「採購員」可看部門及子部門的採購單，但只能改／刪自己的：
INSERT INTO st_role_grant (sys_company_id, role_id, model_id, action, scope) VALUES
  ('acme', 'Buyer', 'PurchaseOrder', 2 /*Read*/,   4 /*DeptAndSub*/),
  ('acme', 'Buyer', 'PurchaseOrder', 4 /*Update*/, 2 /*Own*/),
  ('acme', 'Buyer', 'PurchaseOrder', 8 /*Delete*/, 2 /*Own*/);
-- scope = ScopeStrategy：Inherit=0, All=1, Own=2, Dept=3, DeptAndSub=4
-- action = PermissionActions（flags）：Create=1, Read=2, Update=4, Delete=8, Print=16, Export=32

-- 把角色指派給同一家公司的使用者。登入帳號只在擁有該帳號的公司內唯一，所以指派以 row id 指向使用者；
-- 這裡以 '<alice 的 st_user.sys_rowid>' 代表它。
INSERT INTO st_user_role (sys_company_id, user_rowid, role_id) VALUES ('acme', '<alice 的 st_user.sys_rowid>', 'Buyer');
```

`scope = Inherit (0)` → 取 model 該 action 的預設（第 1 節）。

這樣寫入的資料列就會生效，但 `Role` 表單是以 `sys_master_rowid`（角色的 `sys_rowid`）列出角色的授權與使用者，要在表單中維護的資料列請一併寫入這個欄位。在 SQLite 上自行寫入 `sys_rowid` 時，請和框架一樣使用大寫並包含連字號：SQLite 以文字比對 row id。完整的指令碼見[教學第 5 章](../tutorials/05-permissions.md)。

新部署一開始只有一個角色：`db seed-admin` 會在它建立的公司裡建立 `Administrator`，指派給它建立的使用者，並授予每個
model 的每個動作，範圍一律為 `All`（見[初始化新部署](../database/database-settings-guide.md#7-初始化新部署)）。其他角色都由你自行建立。

公司在框架的 `Role` 表單（`RoleBusinessObject`）維護角色，不必手寫這些資料列：角色本身、它的授權與它的使用者。權限模型與使用者
都是直接輸入，輸入當下與儲存時各檢查一次：模型必須是公司的模型且能授與該動作，同一模型的同一動作只出現一次，每位使用者都必須是
這家公司的帳號，或總公司讓它進入這家公司的帳號；已停用的帳號，以及進入權被這家公司停用的帳號，仍可接受。使用者以登入帳號輸入、以 row id 儲存：表單讀取角色時會補上登入帳號，找不到對應使用者的帳號則拒絕。已儲存的角色不能變更代碼，因為授權與指派都以代碼指向它。變更立即生效，本程序如此，其他程序則透過 cache-notify
資料表跟進。這張表單是它自己的 `Role` 模型唯一的成員，`db seed-admin` 會把這個模型授予 `Administrator`。

沒有任何機制阻止管理員移除自己開啟這張表單所需的授權。對同一位使用者與公司再執行一次 `db seed-admin`，就會把 `Administrator`
角色缺少的授權全部補回。

`st_role_grant` 與 `st_user_role` 也帶有 `sys_master_rowid`，也就是所屬角色的 row id，表單靠它連結明細。沒有這個值的資料列
（手寫的，或 1.17.0 之前寫入的）會由 `db upgrade` 依 `role_id` 連到同一家公司裡的角色。

### 維護公司的帳號

公司在框架的 `User` 表單（`UserBusinessObject`）維護帳號。這張表單只列出、讀取與儲存登入公司擁有的帳號，多家公司共用資料庫時也一樣；
其他公司授權給它的帳號不在其中（見[下文](#讓總公司的帳號進入其他公司)）。不論用戶端送來什麼，伺服器都會拒絕下列操作：

- 刪除帳號。請改為取消 `enabled`：該帳號無法登入，它在這家公司的 session 也會結束。
- 變更已儲存帳號的登入代號，或讓新帳號使用公司已有的登入代號。
- 停用自己登入中的帳號。
- 儲存其他公司的帳號或重設其密碼；別處維護之帳號的副本（`is_projection`）也一樣。

以 `st_user` 為資料表的自有表單也受同樣的規則約束：除非它的 business object 衍生自 `UserBusinessObject`，且以 `st_user` 為主表，
否則伺服器會拒絕它對帳號的儲存與刪除。

密碼不是表單的欄位，由 `UserBusinessObject.ResetUserPassword` 設定：帳號必須在呼叫者的 record scope 內，設定後該帳號在這家公司的
session 會結束，重設自己的密碼時也包含自己的 session。沒有密碼的帳號無法登入。使用者以 `SystemBusinessObject.ChangePassword`
變更自己的密碼：它會驗證目前的密碼，保留發出呼叫的 session，並結束其他 session。目前密碼輸入錯誤會累計鎖定，與登入的鎖定分開計算。
新密碼的長度為 8 到 1024 個字元。

Blazor 與 Avalonia 前端都提供這兩項操作。`User` 表單的清單對擁有 `Update` 的使用者顯示**重設密碼**，沒有刪除；新增帳號儲存後會開啟同一個對話框，
取消時帳號仍會保留，但設定密碼之前無法登入。外殼的**變更密碼**在使用者名稱的選單中，窄螢幕則在導覽選單最下方。要讓同事能使用系統，
請在 `User` 新增帳號並設定密碼，在 `Role` 把登入代號加入角色，再到這位同事的 `Employee` 資料選取該帳號。

> **`User` 模型只應授予管理員。** 持有 `Update` 的人可以設定管理員的密碼，再以該管理員的身分登入，所以這項授權等同公司內的所有權限。
> 這張表單是該模型唯一的成員，`db seed-admin` 會把模型授予 `Administrator`。它的動作有 `Create`、`Read` 與 `Update`。

session 會記住登入時使用的是哪一組密碼。登入進行到一半時，若密碼被重設或帳號被停用，不會留下 session。登入時若替換了強度較弱的既存雜湊，
該 session 不受影響；同一帳號較早的 session 在伺服器不再快取它之後，可能需要重新登入。

這張表單的儲存與密碼重設一律記在變更軸並標為敏感，不受公司的稽核規則與 `AuditLogOptions.ChangeEnabled` 影響，除非關掉
`AuditLogOptions.Enabled`。稽核紀錄不含密碼或其雜湊。

### 讓總公司的帳號進入其他公司

在[公司集團](../database/database-settings-guide.md#56-租戶與公司集團)中，由總公司決定它的帳號可以進入同一個租戶的哪些公司。
總公司的 `User` 表單清單對擁有 `Update` 的使用者顯示**可進入的公司**，開啟列出各公司的對話框：勾選代表讓該帳號進入；取消勾選會先詢問，
再刪除授權、移除該帳號在那家公司的角色，並結束它在那裡的 session。員工資料保留。
帳號與授權的存放位置見[部署情境](../guides/deployment-scenarios.md#1-四種情境)的圖。

集團的其他公司，在選單的 `User` 表單之後有**集團帳號**頁，供擁有該表單 `Read` 的使用者使用。它列出可以進入的帳號，以及它們在這家公司的角色。
擁有 `Update` 的使用者可以停用或啟用帳號的進入權；停用會結束它在這裡的 session，角色保留。總公司看得到已停用，但不能替它啟用。
取消勾選再重新勾選，則是一筆新的授權，狀態為啟用；帳號回來時沒有任何角色，在那家公司指派角色之前什麼都不能做。
這些公司不能自行讓帳號進入，也不能修改帳號，但可以在 `Role` 表單指派角色，並在 `Employee` 表單把帳號連結到員工；員工表單的帳號查詢視窗
也會列出可以進入的帳號。

這些規則由伺服器在 `UserBusinessObject` 的 `GetCompanyAccess`、`SetCompanyAccess`、`GetGroupAccounts` 與 `SetGroupAccountEnabled`
執行，公司一律取自 session：

- 只有總公司能新增或刪除授權，而且只限它擁有的帳號。
- 一家公司自己的帳號與可以進入的帳號，不能有相同的登入代號。新增授權與建立帳號時都會檢查。
- 停用帳號、重設或變更密碼，會結束它在所有可進入公司的 session。
- 不是集團時，這些 action 會被拒絕，`st_user_access` 中留下的授權也不會讓任何人進入。其他租戶的公司一律無法進入：對它們的授權會被拒絕，
  以其他方式寫入的也不會生效。總公司停用時，同樣不會讓任何人進入。
- 登入時與 session 期間，帳號與授權一律讀取總公司的資料庫，不讀其他資料庫中的副本（見[資料庫設定指南 §5.6](../database/database-settings-guide.md#56-租戶與公司集團)）。
- 公司在不同資料庫時，若同一時間在某家公司建立帳號、又授權同代號的帳號進入，可能出現相同的登入代號。這時登入的是該公司自己的帳號，
  被授權的帳號無法登入。
- 公司在不同資料庫時，角色在授權刪除之後另外移除。移除失敗時，總公司會看到指出該公司的錯誤；帳號仍然無法再進入，而且下次讓它進入之前會先移除這些角色。
- 任何表單都不能寫入 `st_user_access`。

這些變更與帳號的變更一樣會寫入稽核紀錄，記在執行變更的公司。

## 4. 連結使用者與員工（部門 scope 需要）

部門／擁有者 scope 需解析**當前使用者 → 所屬部門**。使用者（`st_user`）透過 `st_employee.user_rowid` 連到員工（`st_employee`，company DB）：

```
st_user.sys_rowid  ──(st_employee.user_rowid)──▶  st_employee  ──(dept_rowid)──▶  st_department
```

登入時框架一次性解析 `user → employee → 部門`，把 `UserRowId`、`EmployeeRowId`、`DeptRowId` 快照進 session，之後 scope 過濾零 DB。未綁員工的使用者其 employee/部門為空——`Own` 仍會比對 `UserRowId`，`Dept`/`DeptAndSub` 則不匹配任何列（fail-closed）。

`Employee` 表單以登入帳號欄位連結兩者，查詢視窗從 `User` 表單挑選帳號。儲存時，不能進入這家公司的帳號（既不屬於這家公司，也沒有總公司給予且已啟用的進入權）與已連到另一位員工的帳號都會被拒絕；
先前已儲存的連結可以保留。這項檢查適用於所有以 `st_employee` 為資料表的表單。它先讀取再寫入，而該欄位沒有唯一索引，所以兩筆同時進行的
儲存仍可能把同一個帳號連結兩次。查詢視窗會套用 `User` 模型的 `Read` 記錄範圍，所以負責連結帳號的人需要該模型的 `Read`，但不需要 `Update`。

由於這些資料列決定記錄範圍，框架的 `Department` 與 `Employee` 表單屬於 `Department` 與 `Employee` 權限模型，兩者隨框架的
`PermissionModels.xml` 提供；框架的 `ProgramSettings.xml` 登記了這兩張表單。能編輯它們的使用者，可以把自己的員工資料移到最上層部門，擴大他持有的每個 `Dept`／`DeptAndSub`
範圍。這兩個模型的 `Create`、`Update`、`Delete` 只授權給負責維護組織的角色。需要在其他表單挑選部門或員工的角色，請授予 `Read`：
`GetLookup` 不經過動作閘門，但會套用 `Read` 的記錄範圍（第 5 節），沒有 `Read` 的角色找不到任何候選資料。範圍請用 `All`：這兩張表單都沒有標記部門或擁有者欄位，所以在它們上面的 `Dept`、`DeptAndSub` 或 `Own` 授權不會放行任何資料。

`DefinePath` 已有自己 `ProgramSettings.xml` 的部署會保留它：寫入框架預設定義時預設不會覆寫既有檔案（`MaterializeOptions.Overwrite`）。
這類部署要在其中登記 `Department` 與 `Employee` 及它們提供的動作，再把這兩個模型授權給角色；在此之前，對這兩張表單的每次呼叫都會被拒絕，
host 啟動時也會記錄一則列出它們的警告。

## 5. enforcement 行為

### 層一 — 動作 gate

`FormBusinessObject` 執行前先判 `(model, action)`：

- `GetList` / `GetData` / `GetNewData` → `Read`
- `Save` → 逐列依 `RowState`：`Added`→`Create`、`Modified`→`Update`、`Deleted`→`Delete`
- `Delete` → `Delete`
- `GetLookup` **不**套動作 gate：沒權限瀏覽目標表單的使用者，仍需要從中挑選參照值。它能露出的範圍由表單的 `LookupFields` 與下方的 record scope 界定。

多角色 **OR 聯集**（能力累加）。未過 → 拋 `ForbiddenException`。

### 層二 — record scope

**讀取**（`GetList`、`GetData`、`GetLookup`）把 `Read` scope filter `AND` 進查詢。越範圍列被過濾掉；越範圍的單列查詢回 `null`（與「查無」不可區分，呼叫端無法探測看不到的列）。若某個 BO 的開窗必須提供所有列（例如共用的單位或幣別清單），可覆寫 `LookupAppliesRecordScope` 回傳 `false`，讓 `GetLookup` 不套 scope。

`GetList` 也限制呼叫端能指名的欄位：篩選與排序欄必須是表單該表宣告過的欄位，受保護欄位（見第 12 節）不能被選取、篩選或排序。未指定分頁的呼叫只回第一頁，筆數為 `PagingOptions.MaxPageSize`。

**寫入**由對 DB 的**權威 re-query** 把關——`WHERE sys_rowid = id AND <scope>`——而**非**評估送來的 payload。偽造的 DataSet 無法 relabel 繞過。

- `Save` 會檢查 payload 中每一筆既存主表列（`RowState` 非 `Added` 者）：一般以 `Update` scope 檢查，被刪除的列以 `Delete` scope 檢查；檢查的是 UPDATE / DELETE 陳述式實際綁定的 row id（該列的 Original 版本）。只改表身、主表 `Unchanged` 仍算 `Update`。
- `Added` 或 `Modified` 的主表列存檔後留下的值，也必須落在呼叫者的 `Create` 或 `Update` scope 內。這道檢查在 `BeforeSave` 步驟之後、以該列的目前值進行，所以由預設值運算式、覆寫的 `DoBeforeSave` 或 plugin 填入的擁有者／部門值，才是被檢查的值。少了它，只能管自己記錄的使用者就能建立屬於別人的記錄，或把自己的記錄移到別的部門。
- Original 與 Current 的 `sys_rowid` 不同的列一律拒絕；帶了明細列卻沒帶其所屬主表的 payload 也拒絕。
- 明細跟隨主檔：每一筆寫入的明細列都必須指向本 payload 中的主表列，新增或修改的列還必須指向這次存檔不刪除的主表列，沒有指向任何主表列的一律拒絕；每一筆修改或刪除的明細列，在資料庫中必須早已屬於本 payload 的某筆既存主表列。
- `Delete(rowId)` 越範圍 → 不影響任何列、不 cascade。

拒絕時拋 `ForbiddenException`。

### scope 策略

| 策略 | 讀取 filter（與寫入 re-query 同源） |
|------|----------------------------------|
| `All` | 不限制 |
| `Own` | `owner 欄 IN {UserRowId, EmployeeRowId}` |
| `Dept` | `dept 欄 = DeptRowId` **OR** Own |
| `DeptAndSub` | `dept 欄 IN（部門 + 所有後代）` **OR** Own |
| `Inherit` | model 該 action 的預設（再退 Read scope，再退 `All`） |

- `Dept` / `DeptAndSub` **隱含 `Own`**——使用者永遠看得到自己擁有的列。
- **多個 scope 欄**：主表標多個 `Owner` / `Dept` 欄時，同策略對所有標記欄取 **OR 聯集**——如調職單 `from_dept`、`to_dept` 各 `IN` 子樹,任一部門主管都看得到該筆。
- **多角色合併**：任一角色對該 action 授 `All` → 不過濾；否則各策略 **OR 聯集**。
- `Own` 的 owner 欄可能存 user rowid 或 employee rowid（如*登打者* vs *請假人員*）；`IN {UserRowId, EmployeeRowId}` 同時涵蓋兩者，且使用者未必對應員工。

---

# 第二部分 — 前端 capability（動作命令 + 欄權限）

前端以兩份 **capability 快照**（一份以功能為單位、一份以 model 為單位）降級 UI 元素，讓使用者不會被提供無權的命令、或看到無權的敏感資料。它呈現三維度中的**兩個**：**動作維度**化為工具列命令／按鈕狀態、**欄權限維度**化為敏感欄的隱藏／鎖定。這是**純 UX**——後端（第一部分）仍是權威邊界。

## 6. 標記敏感欄位

欄權限維度是 **opt-in**：只標需要控管的欄。絕大多數欄位不標記，照 layout 正常呈現。

```xml
<FormField FieldName="unit_cost" Caption="單價" SensitiveCategory="Cost" />
```

`SensitiveCategory`（預設 `None` = 不控管）是**具名、有限的分類**——`Amount`、`Cost`、`PersonalData`——平行於 `ScopeRole`。設計者挑分類而非自創 id，因此分類集合封閉、可被檢查。它適用於**任何欄位**，主表或明細 Grid 欄皆可。

## 7. Well-known 分類 model

每個非 `None` 分類**依慣例**對應一個 permission model，其 id 等於分類名（`Cost` → `"Cost"` model）。這些就是同一份 `PermissionModels` registry 裡的一般 model——像其他 model 一樣宣告與授權。若標了分類卻無對應 model，`PermissionBindingValidator` 會回報錯誤（見[定義驗證](#定義驗證由宿主呼叫)）。

```sql
-- Viewer 看得到成本但不能改（只授 Read）；Editor 可改（授 Read + Update）。
-- 編輯也需要 Read——只授 Update 而無 Read 會讓該欄被隱藏。
INSERT INTO st_role_grant (sys_company_id, role_id, model_id, action, scope) VALUES
  ('acme', 'CostViewer', 'Cost', 2 /*Read*/,   1 /*All*/),
  ('acme', 'CostEditor', 'Cost', 2 /*Read*/,   1 /*All*/),
  ('acme', 'CostEditor', 'Cost', 4 /*Update*/, 1 /*All*/);
```

分類 gate 是**全公司一致、且與表單自身 model 正交**：看不看得到 `Cost` 欄取決於 `Cost.Read`，*獨立於* `PurchaseOrder.Read`。使用者可能有權讀採購單、卻仍被隱藏成本欄。這貼合 ERP 實務——成本／金額／個資的可見性是**資料分類**問題，應跨所有表單一致、授權一次。

## 8. capability 快照怎麼到前端

登入時，後端對 session 的角色算出兩張表，隨 `Login` 的回應回傳，**零額外請求**：

- **`LoginResponse.ProgramCapabilities`**——一個 `Dictionary<progId, PermissionActions>`，列出每個功能實際能用的動作：功能提供、其 model 能授予、且角色在該 model 上持有的動作（`ComposedPermissionModels.GetAllowedByProgId`）。這就是後端每次呼叫時做的判定（第 2 節），所以前端不必知道功能屬於哪個 model。只有至少有一個動作的功能會出現。
- **`LoginResponse.Capabilities`**——一個 `Dictionary<modelId, PermissionActions>`，列出每個 model 的 action mask（`CompanyRolePermissions.GetAllowedByModel`）。前端用它判定敏感欄的類別 model。只有使用者持有 grant 的 model 會出現。

## 9. 前端如何降級

`ClientInfo.ProgramCapabilities` 與 `ClientInfo.Capabilities`（`Polhem.UI.ApiBridge`）快取這兩份快照（nullable），視圖透過 `AddPolhemUIApiBridge` 以 `ClientInfo` 為底註冊的 `IUserContext.ProgramCapabilities` 與 `IUserContext.Capabilities` 讀它們，由 `Polhem.UI.Core.Permissions.ElementCapabilityResolver`（純函式、UI-agnostic）判定。Avalonia 的視圖（`FormView`、`ListView`）與 Blazor 的 `FormPage` 都會套用，版面那一半經由 `LayoutCapabilityApplier`；未註冊 `IUserContext` 的視圖看不到快照，什麼都不降級。Blazor head 把快照存放在每個 scope 一份的 `BlazorUserContext`（`Polhem.Web.Blazor`），而不是 `ClientInfo`：Blazor Server 網站以一個行程服務多位使用者，所以 scope 是 circuit；Blazor WebAssembly app 則是每個瀏覽器分頁一個 scope。

- **`null` → capability 未啟用 → 什麼都不降級。** session 沒有公司、或不用權限的 app，呈現與過去完全相同。
- **非 null → 已啟用。** 表中缺某功能或 model 即代表對它*無權*。

兩種元素消費 resolver：

- **命令按鈕**（工具列）。每顆按鈕建立時自帶所需 `PermissionActions`（`New`→`Create`、`Edit`→`Update`、`Save`→`Create|Update`、`Delete`→`Delete`、`View`→`Read`）；resolver 的 `CanPerform(...)` 以表單的 `ProgId` 查以功能為單位的快照，採 **any-of** 語意（`Save` 只要使用者有 `Create` 或 `Update` 其一即顯示）。無權按鈕被隱藏。這是**動作維度在前端的 UX 投影**。
- **敏感欄位**。`ResolveField(...)` 讀欄位的 `SensitiveCategory`、查分類 model，依**兩個各自獨立的子 gate** 降級——`Read` 管*可見性*、`Update` 管*可編輯性*——所以一個欄位可以「看得到但不能改」。主表欄與明細 Grid 欄一體適用。

  | `<分類>.Read` | `<分類>.Update` | 結果 |
  |:---:|:---:|---|
  | ✗ | （皆可） | **隱藏**——不渲染該欄 |
  | ✓ | ✗ | **顯示、唯讀**——*例如看得到成本、但不能改* |
  | ✓ | ✓ | **顯示、可編輯** |

  隱藏優先於唯讀——連看都不能看的欄，就不必談能不能改。

> **明細 Grid 的動作（新增／編輯／刪除列）不套 capability。** 明細與主檔同屬一個 aggregate，其列能否編輯跟隨表單編輯模式——而進入編輯模式所需的權限，早已被工具列命令擋掉。只有 Grid 內的敏感*欄位*會降級。

降級不會動到快取定義：前端把它套在**每視圖新生成**的 layout 上，只**收窄**可見性／可編輯性。

## 10. 在 host app 啟用 capability（opt-in）

capability **未接線前一律 inert**，既有 app 不受影響。要啟用：

1. 註冊 bridge，讓視圖讀得到快照：`UIServices.Provider = new ServiceCollection().AddPolhemUIApiBridge().BuildServiceProvider();`（見[開發手冊 § Polhem.UI.* head](../guides/development-cookbook.md#polhemui-headclientinfo)）。
2. 在 `PermissionModels` 宣告 well-known 分類 model（`Amount` / `Cost` / `PersonalData`）並授權（第 7 節）。
3. `SystemApiConnector.LoginAsync` 之後，把回應交給 client 快取：
   ```csharp
   var response = await ClientInfo.SystemApiConnector.LoginAsync(companyId, userId, password);
   ClientInfo.ApplyLoginResult(response);   // 快取公司與 capability 快照，並丟棄前一個租戶的定義快取
   ```
4. 登出時清除：`ClientInfo.ClearCompanyContext();`（同時丟棄定義快取）。

Blazor host（Server 或 WebAssembly）取代第 1、3、4 步：`AddPolhemBlazor` 會把該 scope 的 `BlazorUserContext` 註冊為它的
`IUserContext`，host 把登入結果記錄在它上面、透過它登出：

```csharp
@inject BlazorUserContext UserContext
@inject PolhemApiClient Client
@inject ILogger<SignOutPage> Logger

UserContext.ApplyLoginResult(await Client.System.LoginAsync(companyId, userId, password));   // 為這個 circuit 記錄公司與能力快照

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try
{
    await Client.System.LogoutAsync(timeout.Token);   // 結束伺服器上的 session
}
catch (Exception ex)
{
    // 例外漏出去會讓 circuit 中斷；不論結果如何，使用者在這裡都會登出。
    Logger.LogWarning(ex, "Sign-out was not confirmed by the server.");
}
UserContext.SignOut();                                // 讓 circuit 的 client 登出並清除快照
```

殼層的**登出**兩件事都會做。Local 模式的 client 在呼叫端的執行緒上執行，逾時無法中斷它，所以殼層還會把呼叫移到另一條執行緒。

> **警語 — 欄權限是 UX，不是資料邊界。** `GetList` / `GetData` 仍會回傳敏感欄的值；前端只是把它隱藏／鎖定。繞過標準 UI 的 client 仍可能從 API 取得原始值。請把欄權限視為*呈現層*。任何**絕不能離開伺服器**的資料，應放在**動作**或**列**邊界（第一部分）或自成一個 permission model——而非僅靠 `SensitiveCategory`。伺服器端欄位遮罩屬另案（見非目標）。

---

# 第三部分 — 部署層管理（公司模型之外）

以上全部以公司為範圍：角色、授權、部門樹都是**該公司自己的資料列**，存放在它的 company 資料庫（自己專用的，或以 `sys_company_id` 區分的共用資料庫），session 沒有公司時 `ICompanyAuthorizationService.Can` 一律回 `false`。

同一個請求只從 session 讀一次公司。business object 把這次讀到的內容保存為 `CompanyScope`，交給授權檢查、列範圍與它的 repository，因此這些環節都為同一家公司運作（[ADR-063](../../../maintainers/adr/adr-063-one-company-scope-per-request.md)）。這些服務吃 access token 的多載會自行讀 session，只在沒有 `CompanyScope` 的程式中呼叫。

但有一類資產屬於**整個部署**、不屬於任何公司 —— API 金鑰識別的是呼叫的*應用程式*，不是租戶。用公司層權限去守它，等於讓一家租戶的管理員替所有租戶做決定。因此另立一條平行的判定。

| | 公司層授權 | 部署層授權 |
|---|---|---|
| 介面 | `ICompanyAuthorizationService.Can(companyScope, modelId, action)`；business object 傳入自己的 `CompanyScope` | `IDeploymentAuthorizationService.Can(token, action)` |
| 問題 | 這位使用者能不能**在公司 C 內**做 X？ | 這位呼叫者能不能對**整個部署**做 X？ |
| 身分來源 | 公司資料庫中屬於該公司的 `st_role` / `st_role_grant` / `st_user_role` 資料列 | common 的 `st_operator` 中的維運帳號，以 `OperatorLogin` 登入（見下文） |
| 需要公司脈絡 | 需要 —— 沒進公司就無權 | 不需要 —— 依定義本來就沒有 |

> **兩者互不授予。** 讀寫某公司的資料走第一部分的動作與列邊界，那兩道閘只查該公司的角色。公司管理員在部署層什麼都不是。兩條判定不互相 fallback。

帳號屬於某家公司（[ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md)），而公司的帳號對整個部署不代表任何身分，所以沒有任何公司 session 持有部署層授權。部署層授權屬於**部署維運人員**：common 資料表 `st_operator` 中的帳號，以 `SystemBusinessObject.OperatorLogin` 登入（帳號與密碼，不帶公司），永遠不經過 `Login`。公司帳號無法在那裡登入，維運帳號也無法登入任何公司。

框架的 `DeploymentAuthorizationService` 只對「未過期、帳號仍為啟用，且帳號密碼仍是登入當時那一組」的維運 session 回答 `true`。它從行程內快取（`OperatorInfo`）讀取帳號，而不是每次呼叫都查資料庫。停用帳號或設定密碼都會通知該快取，該帳號的 session 因此結束，之後重新啟用帳號也不會恢復。執行中的伺服端在下一次 cache-notify 輪詢時得知變更；快取本身也會在幾分鐘後到期，這限定了漏接通知的節點還能接受舊 session 的時間。因此部署多台伺服器時必須啟用 cache-notify，維運人員的 session 與其他任何在到期前就結束的 session 都一樣（見 [Session 持久化限制](../architecture/development-constraints.md#session-持久化限制)）。維運 session 沒有公司，所以每個需要公司的呼叫都會被拒絕，和任何尚未進入公司的 session 一樣。

維運帳號只能在主機上建立、停用與重設密碼，透過 `LocalOnly` 方法 `AddOperator`、`DisableOperator` 與 `ResetOperatorPassword`，由主機的 `db operator` 指令呼叫（見[初始化新部署](../database/database-settings-guide.md#7-初始化新部署)）。設定新密碼也會重新啟用帳號。該指令自行建立 business object，不經過 API，所以不需要 session：能執行主機的人就是受信任的。在行程內呼叫它們的用戶端（例如自行載入後端的前端）則和任何 `Authenticated` 方法一樣，必須有仍有效的維運 session：尚未登入的訪客、已登出的使用者與公司的 session 都會被拒絕，而遠端呼叫不論帶什麼都會被拒絕。維運人員以這種方式停用自己的帳號或重設自己的密碼時，發出呼叫的那個 session 也會結束。維運人員可遠端以 `ChangeOperatorPassword` 變更自己的密碼，變更後會結束自己的其他 session，保留發出呼叫的這一個。這個呼叫需要加密的 payload，在瀏覽器內執行的用戶端（WebAssembly）無法送出，所以伺服端在那裡會拒絕，API 金鑰方法也一樣。維運帳號的登入失敗另有自己的鎖定計數，由各行程保存在記憶體中：`db operator reset` 在自己的行程執行，不會清除執行中伺服端的鎖定，請等它自行解除。此外，維運人員的稽核紀錄以 `*` 作為公司。部署的第一把 API 金鑰同樣由維運人員發行，見第 11 節。

### 維運人員的外部登入

維運人員也可以透過 OpenID Connect 提供者登入，例如 Microsoft Entra ID。宿主加入 `Polhem.Hosting.ExternalSignIn`
套件，設定方式見它的 [README](../../../src/Polhem.Hosting.ExternalSignIn/README.zh-TW.md)；提供者由維運人員在系統執行中維護，
在 Blazor Server 外殼的維運主控台的**登入提供者**頁。Avalonia 外殼目前還沒有這些畫面。

- **由伺服器與提供者溝通。** 瀏覽器回到伺服器，伺服器驗證身分後交給前端一次性代碼，前端再以 `OperatorExternalLogin`
  換成 session。提供者的 token 與用戶端密鑰都不會離開伺服器。
- **身分以密碼連結一次。** 某個身分第一次登入時不會取得 session，維運人員要輸入既有帳號的代號與密碼，才會把兩者連結。
  外部登入絕不建立帳號，也絕不以電子郵件地址或姓名決定身分屬於哪個帳號。
- **密碼仍然可用**，所以提供者無法連線時不會把任何人擋在外面。
- **在提供者端停用帳號，不會停用這裡的帳號。** 它只擋下一次外部登入，既有 session 繼續有效，維運人員的密碼也仍可登入。
  請同時以 `db operator disable` 停用維運帳號。
- **變更密碼會保留連結，重設密碼會移除連結。** 知道維運人員密碼的人可能已連結自己的身分，所以密碼外洩後要檢查已連結的
  身分，或在主機以 `db operator reset` 重設密碼。
- **解除連結會結束該維運人員的其他 session。** 維運人員在主控台的**我的帳號**頁解除自己的身分；主機以 `db operator unlink` 移除某個帳號的所有身分。
- **只涵蓋維運人員的提供者。** 公司帳號照舊以 `Login` 登入。

## 11. 部署層授權涵蓋哪些作業

`DeploymentAction` 刻意維持極小，只列框架本身執行的動作：

| 動作 | 受管的作業 |
|------|-----------|
| `ManageApiKey` | `SystemBusinessObject.CreateApiKey`、`ListApiKeys`、`SetApiKeyEnabled`、`SetApiKeyExpiry` —— 發放、列出、啟用／停用與設定 API 金鑰到期 |
| `ReadDbAnomalyLog` | `AuditLogBusinessObject.GetDbAnomalyLog` —— 資料庫異常日誌（`st_log_anomaly_db`），不帶公司、記錄所有租戶的資料庫 id 與 SQL 命令樣板 |
| `ReadCrossCompanyLog` | `AuditLogBusinessObject.GetCrossCompanyLoginLog`、`GetCrossCompanyApiAnomalyLog`、`GetAuditCompanies` —— 所有公司的登入日誌與 API 異常日誌，以及供篩選用的公司清單。資料異動與資料檢視日誌含有公司自己的業務資料，沒有對應的跨公司查詢，所以維運人員無法讀取。API 異常含例外的訊息，可能引用失敗的那次呼叫裡的值 |
| `ManageOperator` | `SystemBusinessObject.AddOperator`、`DisableOperator`、`ResetOperatorPassword` —— 建立、停用與重設維運帳號，只能在行程內呼叫 |
| `ManageCompany` | `SystemBusinessObject.ListCompanies`、`AddCompany`、`RenameCompany`、`SetCompanyEnabled`、`ListTenants`、`AddTenant`、`RenameTenant`、`SetTenantHeadCompany`、`SetCompanyTenant` —— 列出公司、新增公司及其第一位管理員、改名，以及啟用／停用；並管理[租戶](../database/database-settings-guide.md#56-租戶與公司集團)、租戶的總公司，以及公司屬於哪個租戶。停用公司會拒絕它的登入，並結束它的所有 session。即使 host 換掉 `IDeploymentAuthorizationService`，這些方法仍只接受維運人員的 session |
| `ManageIdentityProvider` | `SystemBusinessObject.ListIdentityProviders`、`SaveIdentityProvider`、`SetIdentityProviderEnabled`、`TestIdentityProvider` —— 維運人員登入所用的外部身分提供者。即使 host 換掉 `IDeploymentAuthorizationService`，這些方法仍只接受維運人員的 session |
| `ManageDefinition` | `SystemBusinessObject.SaveDefine`、`GetCustomizePluginSettings`、`SaveCustomizePluginSettings`，以及用 `GetDefine` 讀取不提供給 client 的型別（例如伺服器設定與權限模型） —— 只能在行程內呼叫；`GetDefine` 例外，client 繪製畫面所需的型別提供給所有已登入的呼叫者 |
| `ManageDatabase` | `SystemBusinessObject.ExecFunc` 的系統函式 `UpgradeTableSchema` 與 `TestConnection` —— 只能在行程內呼叫 |

這些方法全都需要有效的存取權杖，行程內與 HTTP 相同：方法需不需要工作階段，與呼叫是不是本機呼叫，是兩個不同的問題；本機呼叫只略過保護等級（[ADR-071](../../../maintainers/adr/adr-071-user-accounts-owned-by-a-company.md) 決策 11）。因此新部署先在主機上以 `db operator add` 建立第一個維運帳號，再由該維運人員登入並發行第一把 API 金鑰。API 金鑰方法對每個用戶端做這道判定，所以在自行載入後端的前端裡，公司的工作階段與已停用的維運人員都無法管理金鑰。主機程式碼不帶存取權杖、自行建立 business object（`IBusinessObjectFactory`）時不是用戶端：它不經過 API，受到信任，`db operator` 指令就是這樣運作。`ManageOperator`、`ManageDefinition` 與 `ManageDatabase` 的方法在行程內依同樣的規則判定；即使 host 替換了 `IDeploymentAuthorizationService`，也只接受維運人員的工作階段。公司的工作階段仍可讀取 client 繪製畫面所需的定義。應用自己宣告的 `LocalOnly` 函式只檢查是否為行程內呼叫：它的影響是否超出呼叫者的公司，由應用自行判斷。兩個稽核動作對每個呼叫者做這道判定，包括主機程式碼。

## 12. `st_user` 的受保護欄位

框架在 runtime 讓 FormSchema 驅動的資料路徑碰不到 `st_user.password`，不是靠約定：`ProtectedFields` 列有該欄，寫入路徑（`DataFormRepository.Save`）會把它從所有 INSERT / UPDATE 剔除，**即使表單宣告了它**。該欄給的是「成為那個使用者」的權限，而且它的內容是有結構的 ——`PasswordHasher.VerifyPassword` 會從儲存字串裡剖析出迭代次數、鹽與雜湊，表單寫入該欄，存進去的會是驗證器從來不會產生的值。讀取也受保護，因為可以被篩選或排序的欄位，就能一次比對一點地被讀出來：在選取清單、篩選或排序中指名受保護欄位的查詢會被拒絕，要求所有欄位的查詢則會略過它。框架自己只在登入成功後、用來替換強度較弱的既存雜湊時，以及在 `ResetUserPassword` 與 `ChangePassword`（第 3 節）中寫入該欄。`ProtectedFields` 也列有 `st_user.is_projection`（標示別處維護之帳號的副本），並以相同方式保護 `st_operator.password`，只有第三部分開頭所述的維運帳號方法會寫入它。

> **升級注意：** 若部署端原本是透過自建的 `st_user` 維護表單設定密碼，該欄會在存檔時被靜默剔除。請改用 `User` 表單的重設密碼指令；表單無法產生 `VerifyPassword` 接受的值。

框架不出貨任何 `st_user` 資料列。全新部署的第一位使用者由主機的 `db seed-admin` 指令建立（見[初始化新部署](../database/database-settings-guide.md#7-初始化新部署)），它會在指定的公司建立這位使用者；除非指定 `--no-admin-role`，也會給這位使用者第 3 節的 `Administrator` 角色。它不會變更既有使用者，也不寫稽核紀錄，因為它在沒有 session 的情況下執行。

## 13. 稽核留痕

部署層作業記在變更軸（`st_log_change`），`prog_id` 為 `System`，`source` 標明作業（例如 `System.CreateApiKey`、`System.SetApiKeyEnabled`、`System.SetApiKeyExpiry`），操作者一如其他稽核列去正規化寫進 `user_id` / `user_name`。`changes_xml` 帶前後值，因此追蹤得出是啟用還是停用金鑰 —— 兩者同為 `Update`，沒有前後值就分不出來。維運帳號的變更以相同方式記錄；以 `db operator` 進行的變更會記下帳號，但沒有操作者，因為該指令在沒有 session 的情況下執行。

兩個值得知道的性質：

- **一律標為敏感**（`is_sensitive`），把日誌篩到只剩重點時仍看得到它們。
- **不受 `AuditLogOptions.ChangeEnabled` 影響。** 那個開關是給「業務資料歷程量太大」用的；管理部署的金鑰既不日常、量也不大。關掉它這些留痕照樣寫入 —— 只有整個關掉 `AuditLogOptions.Enabled` 才會停。

API 金鑰的稽核列記錄金鑰的 id、名稱、類型、聯絡人與到期時間，**絕不**記錄祕密段或其雜湊：日誌資料庫是獨立的儲存體，讀者群通常更廣。

---

## 定義驗證（由宿主呼叫）

`PermissionBindingValidator.Validate(schemas, models)` 依權限 registry 驗證表單欄位上的權限標記：
`ScopeRole` 只標在主表、每個非 `None` 的 `SensitiveCategory` 都有對應的 well-known model。
每個違規回傳一則訊息，定義正確時回傳空清單。

**框架不會替你呼叫它。** 這兩種錯誤都不會讓應用啟動失敗，而是延後成「權限判定與預期不同」。
例如明細表上的 `ScopeRole` 會被忽略，那張表就沒有自己的 record scope。請自行在
「失敗成本低」的位置呼叫：宿主啟動時、部署冒煙測試、或在 CI 對 `DefinePath` 下的定義跑一次。

框架在啟動時檢查的是每張已存表單能不能被使用：以 `AddPolhemFramework` 建立的宿主會記錄警告，列出
`ProgramSettings` 沒有登記、沒有宣告 `Actions`、或提供了所屬 model 無法授予之動作的表單，因為對這些表單的每次呼叫都會被拒絕。
model 只由定義合成，不考慮公司自己的 model。這則警告不會讓宿主停止。

建置時，分析器規則 [POLHEM1009 與 POLHEM2009 至 POLHEM2011](../reference/analyzer-rules.md) 會更早在定義檔中回報同類錯誤：
仍帶有 `PermissionModelId` 的 FormSchema、`ProgramSettings.xml` 沒有登記的模型成員、被兩個模型列出的 ProgId，以及所屬模型沒有涵蓋其
`Actions` 的功能。

```csharp
var errors = PermissionBindingValidator.Validate(allFormSchemas, permissionModels);
if (errors.Count > 0)
    throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
```

## 快取與失效

- 角色／授權／user-role 與公司的權限 model 載入 per-company `CompanyRolePermissions` 快取；部門樹載入 per-company `DepartmentTree` 快取。兩者皆 DB 來源，由 common cache-notify poller 失效。
- `SessionInfo.CompanyScope`（一個 `SessionCompanyScope`）持有請求時快照（`Roles`、`UserRowId`、`EmployeeRowId`、`DeptRowId`），登入時填入、`Logout` 時隨 session 一併移除。session 不會更換公司，所以判定不會看到甲公司的角色配上乙公司的 row id。
- 前端 capability 快照（`ClientInfo.ProgramCapabilities`、`ClientInfo.Capabilities`）同為某時間點：登入時填入、登出 / 換 token 時清除。授權變更後需重新登入才會刷新。
- 快照為某時間點：改配置對「走快取的判定」即時反映（`Can` 現查快取）；既有 session 的 role/employee/部門快照於下次登入時更新。

## 傳輸與憑證強化（正式環境）

- **強制 HTTPS。** `Login` 宣告為 `ApiProtectionLevel.Public`：`SystemApiConnector.LoginAsync` 以 `PayloadFormat.Encoded`（序列化 + 壓縮 + Base64，**非加密**）承載密碼，JavaScript 用戶端也可能以 Plain 送出。`ChangePassword` 與 `ResetUserPassword` 為了 WebAssembly 用戶端也接受 encoded 酬載：其他 .NET 用戶端都會加密，但伺服器不強制。RSA 握手只保護 server 回傳的 session key，而瀏覽器（WebAssembly）用戶端會略過它。因此傳輸機密性完全仰賴 TLS。正式環境所有端點務必以 HTTPS 提供（並啟用 HSTS），切勿以純 HTTP 暴露 JSON-RPC 端點。
- **發放 API 金鑰。** 在 `st_api_key` 有任一把啟用中的金鑰之前，預設 `ApiAuthorizationValidator` 接受任何非空的 `X-Api-Key`；有了之後，只有已發放、啟用中、未到期的金鑰能通過。呼叫了 `AddPolhemApiKeyGateCheck` 的宿主會在啟動時回報閘門未生效，在 Development 以外的環境以錯誤等級記錄。API 金鑰識別的是呼叫的應用程式；使用者認證無論如何都走 Bearer access token。見 [API 金鑰管理](api-key-management.md)。需要不同傳輸層檢查的宿主，在 service collection 註冊自己的 `IApiAuthorizationValidator`。

## 非目標

- **宣告式自訂命令模型** — 標準工具列命令目前於程式碼標記（第 9 節）；把 Print / Export / Approve 做成*資料驅動*的 `FormLayout` element 尚未模型化。未來加入時，自訂命令會自帶 opt-in 的 `PermissionActions`。
- **後端欄位遮罩** — 欄權限維度是前端 UX。伺服器端對敏感欄的遮罩（讓其值永不離開伺服器）尚未實作；今日對硬性資料機密請改用動作／列邊界。
