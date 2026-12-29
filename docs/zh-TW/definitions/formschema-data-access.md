<!-- source: en/definitions/formschema-data-access.md blob: 8f751386d7657e83a198dda4bce81d2a928bc001 -->
# FormSchema 驅動的資料庫存取

[English](../../en/definitions/formschema-data-access.md) · [← 文件索引](../README.md)

> Polhem.Db 如何在執行期把 `FormSchema` 變成 SQL

---

## 目錄

1. [它做什麼](#1-它做什麼)
2. [為什麼不是 ORM](#2-為什麼不是-orm)
3. [核心概念](#3-核心概念)
4. [範例](#4-範例)
5. [實作對應](#5-實作對應)
6. [適用與不適用場景](#6-適用與不適用場景)
7. [限制與設計取捨](#7-限制與設計取捨)
8. [延伸閱讀](#8-延伸閱讀)

---

## 1. 它做什麼

Polhem.Db 以 `FormSchema` 為單位描述業務實體，透過外鍵欄位（`RelationProgId`）將 `FormSchema` 串成關聯鏈，執行階段動態組出 SELECT / INSERT / UPDATE / DELETE 語法，產出資料以 `DataSet` 承載，**不依賴強型別 entity class**。

這**不是 ORM 的子集或變體**，而是與 ORM 平行的另一種資料存取做法。

---

## 2. 為什麼不是 ORM

ORM（Object-Relational Mapping）解決的是「OOP 物件模型 ↔ 關聯模型」之間的 impedance mismatch；Polhem.Db 解決的是「業務表單模型 ↔ 關聯模型」之間的對映。映射兩端不同，整體取捨自然不同。

### 2.1 核心差異對照

| 面向 | ORM | FormSchema 驅動 |
|---|---|---|
| 映射對象 | **物件**（編譯期類別） | **定義**（執行期 `FormSchema`） |
| 載體 | typed object graph | `DataSet` / `DataTable` |
| 模型形式 | C# class + attribute | `FormSchema` 物件（執行期快取；可由 XML 等格式持久化） |
| 關聯層級 | 資料表（Table-Level） | 表單（Form-Level） |
| 變更模型 | 改類別 → 重編 → 重佈署 | 改定義 → 重載快取 → 立即生效 |
| 查詢介面 | LINQ + Expression Tree | `FilterNode` + 欄位字串 |
| 物件實例化 | 自動 hydration 為 entity 實例 | 不實例化，欄位以 `DataRow` 承載 |
| 變更追蹤 | Identity Map / Change Tracking（追蹤 entity 屬性） | `DataRow.RowState` + `DataSet.GetChanges()`（DataSet 內建逐列狀態機） |

### 2.2 為什麼選這條路

企業資訊系統的高頻變動會讓編譯期綁定的 ORM 付出沉重代價：

- **動態欄位**：欄位依角色／權限／公司別動態出現或隱藏，強型別類別需大量條件分支
- **客製化欄位**：不同客戶的部署中，同一張表單可能有不同欄位，類別變體會爆炸
- **多租戶**：同一套部署的租戶共用一份 `FormSchema`，但各自可以有自己的 `FormLayout`，顯示其中不同的欄位，編譯期綁定難以承擔
- **動態關聯來源**：同一張表單在不同情境參照不同來源（例如報價單在不同流程關聯不同客戶來源）

Polhem.Db 把這些「變」的部分外推到執行期可重新載入的 `FormSchema` 定義，重編程式不再是日常操作的代價。

---

## 3. 核心概念

### 3.1 表單級關聯（Form-Level Relation）

這裡的關聯**不是**「這張表的 FK 指向那張表的 PK」，而是「這張表單參照另一張表單」。

定義位置在 `FormField.RelationProgId`。`FormSchema` 在執行階段為**快取物件**，XML 是其常見的持久化格式之一（理論上亦可由資料庫、JSON 等其他來源載入）；下面以 XML 形式呈現便於閱讀：

```xml
<FormField FieldName="pm_rowid" RelationProgId="Employee">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_name" DestinationField="ref_pm_name"/>
  </RelationFieldMappings>
</FormField>
```

`RelationProgId="Employee"` 指向另一個 `FormSchema`，**不是**指向資料表。這層抽象讓「表單」成為業務實體單位，而非 raw table。

### 3.2 單階宣告、多階執行

**每張 `FormSchema` 只宣告自己直接參照的下一層**，不需描述更深的關聯。多層 JOIN 在執行期沿著 `FormSchema` 鏈遞迴展開。

```
Project    宣告： pm_rowid    → Employee
Employee   宣告： dept_rowid  → Department

開發者寫 Project → ref_pm_dept_name 時：
執行期自動展開： Project → Employee → Department（兩層 JOIN）
```

開發者的心智負擔等同 single-hop（每張 `FormSchema` 只看一層），但 SQL 產出可任意深。

### 3.3 在 Definition-Driven Architecture 中的位置

```
Definition-Driven Architecture（整體架構）
└── FormSchema（Single Source of Truth）
    ├── 驅動 UI    → FormLayout
    ├── 驅動 DB    → TableSchema
    ├── 驅動驗證  → Rules（FormRule）
    └── 驅動資料存取 → SQL 產生（本文件）
```

執行期產生 SQL 是 DDA 在資料存取層的具體做法，與 `FormLayout` / `TableSchema` 並列為 `FormSchema` 的三大投影面向。

### 3.4 只在查詢選取時套用的對應（LookupOnly）

同一組 `RelationFieldMappings` 也決定使用者在查詢視窗選取資料後要回寫什麼：選到那筆的 `sys_rowid` 寫進外鍵欄位，每筆對應的來源值寫進目的欄位。有時選取時要帶回的不只 JOIN 會讀的那些。以同時存放員工與部門的請假單為例，選員工時應該一併填入請假單自己的部門：

```xml
<FormField FieldName="emp_rowid" RelationProgId="Employee">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_id"        DestinationField="ref_emp_id" />
    <FieldMapping SourceField="sys_name"      DestinationField="ref_emp_name" />
    <FieldMapping SourceField="dept_rowid"    DestinationField="dept_rowid"    LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_id"   DestinationField="ref_dept_id"   LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_name" DestinationField="ref_dept_name" LookupOnly="true" />
  </RelationFieldMappings>
</FormField>
<FormField FieldName="dept_rowid" RelationProgId="Department">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_id"   DestinationField="ref_dept_id" />
    <FieldMapping SourceField="sys_name" DestinationField="ref_dept_name" />
  </RelationFieldMappings>
</FormField>
```

標記 `LookupOnly="true"` 的對應會在查詢選取時回寫，但**完全不參與 SQL 產生**：

- `dept_rowid` 是請假單自己存的欄位。若員工的關聯把它也 JOIN 進來，對 `dept_rowid` 下的 `WHERE` 和 `ORDER BY` 就會讀到員工**目前**的部門，而不是請假單上存的部門。
- `ref_dept_id` / `ref_dept_name` 由 `dept_rowid` 的 JOIN 帶出。LookupOnly 的那兩筆只是讓畫面在存檔、重新載入之前保持一致。

兩個條件：

- 來源欄位必須列在目標表單的 `LookupFields` 裡，因為查詢視窗只回傳這些欄位。缺少時，套用選取結果的當下就會報錯；外鍵設定了回呼後端時例外（§3.5）。
- 只被 LookupOnly 對應寫入的關聯欄位（`Type="RelationField"`）每次重新載入都是空的。analyzer POLHEM1006 會回報；請在該值來源的外鍵上補一筆一般對應。

### 3.5 欄位異動時由後端帶回整列的值

查詢視窗只顯示幾個欄位，選取時卻常需要更多：員工的部門，或料號的倉庫、存量、單價。不必放寬 `LookupFields`，而是在欄位上標 `ValueChangeCallback="true"`：

```xml
<FormField FieldName="emp_rowid" RelationProgId="Employee" ValueChangeCallback="true">
  <RelationFieldMappings>
    <FieldMapping SourceField="sys_id"        DestinationField="ref_emp_id" />
    <FieldMapping SourceField="sys_name"      DestinationField="ref_emp_name" />
    <FieldMapping SourceField="dept_rowid"    DestinationField="dept_rowid"    LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_id"   DestinationField="ref_dept_id"   LookupOnly="true" />
    <FieldMapping SourceField="ref_dept_name" DestinationField="ref_dept_name" LookupOnly="true" />
  </RelationFieldMappings>
</FormField>
```

使用者選取員工或在欄位手動輸入值時，UI 會呼叫**正在編輯的表單**（這裡是請假單）的 `FieldValueChange`，帶上欄位、新值與這一列的複本：

- 關聯欄位由後端從被關聯表單讀出選取的那一筆，回傳每筆對應的值，包括查詢視窗沒有顯示的欄位。讀取套用被關聯表單開窗查詢的規則，使用者本來選不到的 id 會回傳錯誤，而不是資料。
- 回傳的值寫入這一列，錯誤與警告會提示使用者。
- 其他欄位也能用同一個旗標：表單的 BO 覆寫 `FieldValueChange`，先呼叫基底方法，再依欄位名稱補值，例如輸入料號時帶回單價並檢查存量。方法說明見 [API 方法參考](../api/api-method-reference.md)。

只有使用者自己的變更會回呼。回呼寫入的值、開窗選取的寫入、清空開窗，都不會再引發回呼，即使那些欄位也標了旗標，所以一次變更最多呼叫一次。DefineEditor 的關聯對話框在對應的來源不在被關聯表單的 `LookupFields` 時，預設勾選這個旗標。設計理由見 [ADR-058](../../../maintainers/adr/adr-058-field-value-change-callback.md)。

---

## 4. 範例

下列範例使用三張 `FormSchema`（簡化版）。所列 SQL 為 `SqlFormCommandBuilder` 的產出，換行經過壓縮：

- `Project`（專案）— `pm_rowid` 參照 `Employee`、`owner_dept_rowid` 參照 `Department`
- `Employee`（員工）— `dept_rowid` 參照 `Department`
- `Department`（部門）— `pm_rowid` 參照 `Employee`（部門主管）

三者都是 `company` 表單，所以每張表都有 `sys_company_id`（見
[ADR-062](../../../maintainers/adr/adr-062-row-level-tenancy.md)）。兩個 `company` 表單之間的 JOIN，還會比對被 JOIN 那一列
與主表那一列的公司（`AND B.[sys_company_id] = A.[sys_company_id]`）：外鍵存的是 row id，可能指向共用同一個資料庫的另一家
公司的資料列。產生器會把它寫在 `ON` 的同一行，範例為了閱讀另起一行。表單 repository 接著會在外層加上對
`A.[sys_company_id]` 的條件，把主表限定在 session 的公司；這個條件使用它自己的參數，下列範例省略了這一層（它也會讓其他
參數的編號往後移）。自己手寫的 SQL 兩者都要自行處理。

### 範例 1：純主檔查詢（無 JOIN）

```csharp
// 透過 DI 取得 defineAccess（例如在 BO / Service ctor 注入）
var projectSchema = defineAccess.GetFormSchema("Project");
var builder = new SqlFormCommandBuilder(projectSchema, defineAccess);
var command = builder.BuildSelect("Project", new FormSelectQuery { SelectFields = "sys_id,sys_name" });
```

**產出 SQL：**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
```

未使用任何參考欄位，不產生 JOIN。

### 範例 2：條件觸發 JOIN

```csharp
var filter = new FilterCondition("ref_pm_name", ComparisonOperator.StartsWith, "張");
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name", Filter = filter });
```

**產出 SQL：**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
LEFT JOIN [st_employee] B ON A.[pm_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
WHERE B.[sys_name] LIKE @p0
```

WHERE 子句用到 `ref_pm_name`（來自 `Employee`），自動加入 `Employee` 的 JOIN。

### 範例 3：排序觸發多層 JOIN

```csharp
var sortFields = new SortFieldCollection
{
    new SortField("ref_pm_dept_name", SortDirection.Asc)
};
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name", SortFields = sortFields });
```

**產出 SQL：**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
LEFT JOIN [st_employee] B ON A.[pm_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
LEFT JOIN [st_department] C ON B.[dept_rowid] = C.[sys_rowid]
    AND C.[sys_company_id] = A.[sys_company_id]
ORDER BY C.[sys_name] ASC
```

`ref_pm_dept_name` 跨越 `Project → Employee → Department` 兩層，沿 `FormSchema` 鏈遞迴展開。

### 範例 4：多參考欄位

```csharp
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name,ref_owner_dept_name,ref_pm_dept_name" });
```

**產出 SQL：**
```sql
SELECT A.[sys_id], A.[sys_name],
       B.[sys_name] AS [ref_owner_dept_name],
       D.[sys_name] AS [ref_pm_dept_name]
FROM [ft_project] A
LEFT JOIN [st_department] B ON A.[owner_dept_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
LEFT JOIN [st_employee]   C ON A.[pm_rowid]         = C.[sys_rowid]
    AND C.[sys_company_id] = A.[sys_company_id]
LEFT JOIN [st_department] D ON C.[dept_rowid]       = D.[sys_rowid]
    AND D.[sys_company_id] = A.[sys_company_id]
```

兩個參考欄位走不同的 `FormSchema` 鏈，分支 JOIN 自動建立。

### 範例 5：複合條件

```csharp
var filterGroup = FilterGroup.All(
    FilterCondition.Contains("sys_name", "專案"),
    FilterCondition.Equal("ref_pm_name", "張三"));
var sortFields = new SortFieldCollection
{
    new SortField("sys_id", SortDirection.Asc)
};
var command = builder.BuildSelect("Project",
    new FormSelectQuery { SelectFields = "sys_id,sys_name", Filter = filterGroup, SortFields = sortFields });
```

**產出 SQL：**
```sql
SELECT A.[sys_id], A.[sys_name]
FROM [ft_project] A
LEFT JOIN [st_employee] B ON A.[pm_rowid] = B.[sys_rowid]
    AND B.[sys_company_id] = A.[sys_company_id]
WHERE (A.[sys_name] LIKE @p0 AND B.[sys_name] = @p1)
ORDER BY A.[sys_id] ASC
```

只有實際被引用的 `FormSchema` 會被 JOIN — 未被使用的關聯不會多 JOIN。

---

## 5. 實作對應

| 元件 | 角色 |
|---|---|
| `Polhem.Definition.Forms.FormSchema` / `FormField` | 資料來源（業務實體與關聯定義） |
| `Polhem.Db.Dml.SelectContextBuilder` | 從 `FormSchema` 鏈遞迴展開 `TableJoin` 集合與 `QueryFieldMapping` |
| `Polhem.Db.Dml.SelectBuilder` | 產生 `SELECT` 子句 |
| `Polhem.Db.Dml.FromBuilder` | 產生 `FROM` 子句（含 JOIN） |
| `Polhem.Db.Dml.WhereBuilder` | 產生 `WHERE` 子句與參數化 |
| `Polhem.Db.Dml.SortBuilder` | 產生 `ORDER BY` 子句 |
| `Polhem.Db.Dml.SelectCommandBuilder` | 整合上述四個 builder（加上處理 `skip` / `take` 分頁的 `LimitBuilder`），產出最終 SELECT `DbCommandSpec`；產生前會拒絕表單資料表未宣告的篩選或排序欄位，以及框架保護的欄位（見 [`ProtectedFields`](../../../src/Polhem.Definition/ProtectedFields.cs)） |
| `Polhem.Db.Dml.DeleteCommandBuilder` | 從 `FormSchema` 與 `FilterNode` 產出單表 DELETE `DbCommandSpec`（`Delete()` 使用；無 JOIN、識別子依方言 quote）。Insert/Update 不再逐列：`DataFormRepository.Save` 改以 `TableSchemaCommandBuilder` 產 `DataTableUpdateSpec`、經 `DataAdapter.Update` 套用（見 [ADR-024](../../../maintainers/adr/adr-024-dataform-save-dataadapter.md)） |
| `Polhem.Db.Dml.IFormCommandBuilder` | 各 DB 方言的入口介面（`SqlFormCommandBuilder`、`PgFormCommandBuilder`、`MySqlFormCommandBuilder`、`OracleFormCommandBuilder`、`SqliteFormCommandBuilder`），方法 `Build{Select,Count,Delete}` 委派至上述共用核心 |

---

## 6. 適用與不適用場景

### 6.1 適用

- `FormSchema` 驅動的 CRUD 操作（NoCode / LowCode 路徑）
- 需要動態欄位、客製化、多租戶的系統
- UI 列表、篩選、排序場景（直接由 `FormSchema` 配置）
- 需要熱更新欄位／關聯定義的環境

### 6.2 不適用

- 報表 / 統計 / 批次匯入：把 SQL 寫在繼承 `RepositoryBase` 的自訂 Repository，由 BO 呼叫
- 複合鍵 JOIN、非等值 JOIN、子查詢、CTE
- 對效能極致敏感的熱點查詢
- 已知不需要動態欄位、且能接受 ORM 編譯成本的場景

> **雙軌策略：`FormSchema` 驅動的 CRUD 由框架產生語法，任意形狀的 SQL 寫在自訂 Repository，由 BO 呼叫。**
> 詳見 [development-cookbook.md](../guides/development-cookbook.md)。

---

## 7. 限制與設計取捨

下列「限制」皆為對應 `FormSchema` 世界觀的合理取捨，不是缺漏：

| 限制 | 為什麼 |
|---|---|
| JOIN 為外鍵等值（FK = PK）；兩邊都是 `company` 表單時再加上公司比對 | `FormSchema` 的 RelationField 一律經 `RowId` 等值參照；公司比對讓外鍵碰不到另一家公司的資料列 |
| JOIN 對象必為實體表（無子查詢 / CTE / TVF） | `FormSchema` 對映實體表，沒有「子查詢式表單」的概念 |
| 主表別名固定為 `A` | 與 `SelectContextBuilder` 的別名生成器一致（`A → B → ... → Z → ZA → ZB`，跳過 SQL 保留字） |
| 篩選與排序只能使用表單宣告的欄位 | 可以比較的欄位就能被逐次比較讀出，所以表單的欄位清單就是查詢能觸及的範圍；未宣告或受保護的欄位會拋出 `InvalidOperationException` |
| 不支援多層 master-detail 同時組裝 | 主檔／明細透過 `DataSet` 多 `DataTable` 組裝，由 BO 層處理 |

---

## 8. 延伸閱讀

- [架構總覽](../architecture/architecture-overview.md)：Polhem 的整體架構
- [ADR-005：FormSchema 定義驅動架構](../../../maintainers/adr/adr-005-formschema-driven.md)：本文做法上位的設計決策
- [ADR-058：欄位異動回呼](../../../maintainers/adr/adr-058-field-value-change-callback.md)：欄位異動為何由自身表單的 BO 帶回整列的值
- [專有名詞對照表](../reference/terminology.md)：相關名詞的中英文對照
- [Polhem.Db README](../../../src/Polhem.Db/README.zh-TW.md)：Polhem.Db 套件總覽
- [開發指引](../guides/development-cookbook.md)：FormSchema 驅動開發、雙軌策略
