<!-- source: en/database/database-dialect-differences.md blob: 4883efd138309e981d389beacec31449b349a94c -->
# 資料庫方言差異（DDL）

[English](../../en/database/database-dialect-differences.md) · [← 文件索引](../README.md)

Polhem 由單一份 `TableSchema` 定義產生 DDL（CREATE TABLE / ALTER TABLE），並把各資料庫的差異封裝在 `src/Polhem.Db/Providers/<Dialect>/` 底下的方言 adapter 內。應用開發者通常感覺不到這些差異——框架自身的 CRUD、seed 與 schema 升級路徑都已統一處理。

本文件彙整「當你手動撰寫 schema 定義或 hand-written SQL（例如測試 helper 的 `INSERT`、migration 腳本）時**會外露**」的 DDL 規則與**例外**。涵蓋所有支援的引擎：**SQL Server、PostgreSQL、MySQL、Oracle、SQLite**。

> 相關、聚焦於單一主題的文件：
> - [database-naming-conventions.md](database-naming-conventions.md) §5 — 識別符大小寫敏感性與引號方式。
> - [database-schema-upgrade.md](database-schema-upgrade.md) §4 — ALTER vs 重建的決策與各方言 ALTER 能力。
> - [src/Polhem.Db/README.zh-TW.md](../../../src/Polhem.Db/README.zh-TW.md) — SQLite 限制與 Oracle 識別符策略。

---

## 1. 為什麼文字與數值欄位預設 `NOT NULL`

這是框架刻意的設計決策，放在最前面說明，因為它是底下多數例外的根源。

`DbField.AllowNull` **預設為 `false`**（[DbField.cs](../../../src/Polhem.Definition/Database/DbField.cs)）。規則如下：

| 欄位類別 | 是否可為 null | 預設值 |
|---------|-------------|-------|
| **文字**（`String`、`Text`、`Time`） | `NOT NULL` | 空字串 `''` |
| **數值**（`Short`、`Integer`、`Long`、`Decimal`、`Currency`、`Boolean`） | `NOT NULL` | `0` |
| **Date / DateTime** | 未特別標示則 `NOT NULL` | 當下的 UTC 日期／時間 |
| **Guid** | 未特別標示則 `NOT NULL` | 空 GUID；`sys_rowid` 為新產生的 GUID |
| **Binary** | 未特別標示則 `NOT NULL` | 無：每個 `INSERT` 都必須提供值 |
| 真正需要 null 的欄位（例如「失效／到期時間」、選填的二進位） | **明確**設 `AllowNull="true"` | 無 |

### 原由

讓文字與數值欄位允許 `NULL`，會強迫每個使用端——應用程式碼**與** hand-written SQL——都得防範 null：

- `WHERE col = ''` 不會匹配 `NULL` 列，你得處處寫 `WHERE col IS NULL OR col = ''`。
- 聚合、join、字串運算都需要 `COALESCE` 或 null 判斷。
- C# 使用端只要漏了 null 檢查就可能 `NullReferenceException`。

透過保證「文字永不為 null、數值永不為 null」，框架讓你可以把空字串與 `0` 當成唯一的「空值」語意，完全省去 null 處理。**不要反射性地加 `AllowNull="true"`**——只有當欄位存在空字串或 `0` 無法表達的、真正的「未知／未設定」狀態時才設（典型是 session 到期時間之類的 `DateTime`，或選填的二進位 payload）。

### 資料庫牴觸此原則時如何仍守住保證

有兩個引擎無法直接實現「文字 `NOT NULL` 且預設空字串」。框架仍守住這個**契約**——見 [§3](#3-兩個硬性的-nullability-例外) 的兩個硬性例外。

---

## 2. 內建預設值運算式

對於沒有明確 `DefaultValue` 的 `NOT NULL` 欄位，各方言會輸出各自的預設值運算式。（當 `AllowNull="true"` 時，任何方言都**不**輸出預設值。）

| `FieldDbType` | SQL Server | PostgreSQL | MySQL | Oracle | SQLite |
|---------------|-----------|------------|-------|--------|--------|
| `String` / `Time` | `N''` | `''` | `''` | *（nullable — 見 §3.1）* | `''` |
| `Text` | `N''` | `''` | *（無 — 見 §3.2）* | *（nullable — 見 §3.1）* | `''` |
| `Short`/`Integer`/`Long`/`Decimal`/`Currency`/`Boolean` | `0` | `0`（`Boolean` 為 `FALSE`） | `0` | `0` | `0` |
| `Date` | `getutcdate()` | `(NOW() AT TIME ZONE 'UTC')` | `(UTC_DATE())` | `TRUNC(SYS_EXTRACT_UTC(SYSTIMESTAMP))` | `(datetime('now', 'start of day'))` |
| `DateTime` | `getutcdate()` | `(NOW() AT TIME ZONE 'UTC')` | `(UTC_TIMESTAMP(6))` | `SYS_EXTRACT_UTC(SYSTIMESTAMP)` | `CURRENT_TIMESTAMP` |
| `Guid` | `'00000000-0000-0000-0000-000000000000'` | `'00000000-0000-0000-0000-000000000000'` | `'00000000-0000-0000-0000-000000000000'` | `HEXTORAW('00000000000000000000000000000000')` | `'00000000-0000-0000-0000-000000000000'` |
| 名為 `sys_rowid` 的 `Guid` | `newid()` | `gen_random_uuid()` | `(UUID())` | `SYS_GUID()` | 以連字號連接的隨機十六進位字元 |
| `Binary`、`AutoIncrement` | *（無）* | *（無）* | *（無）* | *（無）* | *（無）* |

SQL Server 會在輸出的運算式外再包一層括號（`DEFAULT (N'')`）。

備註：

- **時間類預設值一律採 UTC 形式**。框架的時間欄位以 UTC 儲存（見
  [時區處理](datetime-timezone.md)），而 `DEFAULT` 正是「SQL 未指定該欄位值」時實際寫入
  資料的路徑：呼叫端自寫 INSERT 而省略該欄，以及 `ALTER TABLE ADD COLUMN` 對既有列的回填。
  詳見 [ADR-032](../../../maintainers/adr/adr-032-datetime-timezone.md) 的 D9b。
- **MySQL** 的函式型預設值需用括號包成*運算式*形式（`(UUID())`、`(UTC_DATE())`、`(UTC_TIMESTAMP(6))`），因為 MySQL 8.0.13+ 只有 `CURRENT_TIMESTAMP` 可以不加括號當預設值；其他非字面值的預設值都必須以括號*運算式*形式呈現。
- **`Date` 預設值只保留日期**。SQL Server 與 PostgreSQL 的 `DATE` 本身就會捨去時間；Oracle 的 `DATE` 會保留時間，所以用 `TRUNC` 截到當天零點；SQLite 沒有日期型別，預設值寫入的是儲存日期時繫結的文字（`yyyy-MM-dd 00:00:00`）。因此取用預設值的資料列，以當天篩選時能比對得到。較早版本的 Polhem 在 Oracle 或 SQLite 建立的欄位帶著舊預設值（同時存入時間）；讀回時會被視為差異，所以下一次升級會把它換成目前的預設值：Oracle 就地修改，SQLite 則重建資料表。資料列的值都會保留，包括舊預設值存入的時間。
- **只有 `sys_rowid` 會產生 GUID**。其他 `Guid` 欄都是關聯（`user_rowid`、`dept_rowid`、`sys_master_rowid`）或由呼叫端提供的值，而框架把 `Guid.Empty` 視為「沒有關聯」。所以寫入資料時沒有列出這類欄位（種子、自寫的 INSERT，或 `ALTER TABLE ADD COLUMN` 回填的既有資料列），得到的是空 GUID，而不是指向不存在資料的關聯。
- **Polhem 1.16 以前建立的 Guid 欄**帶著產生 GUID 的預設值。下一次升級會把它換成空 GUID：SQL Server、PostgreSQL、MySQL 與 Oracle 就地修改，SQLite 則重建資料表。資料列的值都會保留，所以曾經取用舊預設值的資料列，仍存著一個不指向任何資料的 GUID；框架無法得知欄位關聯到哪張表，找出並清除這些值須由應用程式自行處理。
- **SQLite** 無原生 UUID 產生器，預設值以連字號連接數組隨機的十六進位字元：唯一但非嚴格 v4，對 row id 已足夠。連字號不可省略，因為 SQLite 以文字比對 GUID，而 `Guid` 參數帶有連字號。
- **Boolean 字面值**：框架的標準形式是 `"1"` / `"0"`。PostgreSQL 的 `BOOLEAN` 欄不接受這兩者，故 PG 方言在輸出 SQL 的邊界將其轉為 `TRUE` / `FALSE`。其他方言皆接受 `1` / `0`。

### 明確的 `DefaultValue`

`DbField.DefaultValue` 會取代內建預設值，而它如何進入 DDL 取決於欄位型別（[DefaultValueLiteral.cs](../../../src/Polhem.Db/Providers/DefaultValueLiteral.cs)）：

- **`String`、`Text`、`Time`**：由各方言加引號並跳脫（SQL Server 為 `N'...'`；MySQL 另外跳脫反斜線）。MySQL 與 Oracle 對 `Text` 欄仍不輸出預設值（§3）。
- **`Short`、`Integer`、`Long`、`Decimal`、`Currency`、`Boolean`**：不加引號直接寫入 DDL，因此值必須是該型別的純字面值：帶正負號的整數、以 `.` 為小數點的十進位數，或 `Boolean` 的 `0` / `1`。其他值會讓 DDL 產生時拋出 `InvalidOperationException`（「... is not a valid ... literal」）。
- **`Date`、`DateTime`、`Guid`、`Binary`**：這些型別沒有不加引號的字面值形式，所以明確給值同樣會被拒絕（Oracle 對 `Binary` 則是直接捨棄）。`DefaultValue` 留空即可使用內建預設值。

---

## 3. 兩個硬性的 nullability 例外

這是最容易造成「其他資料庫都過、只有一個引擎掛」的規則。

### 3.1 Oracle：`''` 就是 `NULL`

Oracle 沒有「非 null 的空字串」——`''` **就是** `NULL`。所以 `VARCHAR2(n) DEFAULT '' NOT NULL` 是自相矛盾的（`DEFAULT ''` 即 `DEFAULT NULL`，與 `NOT NULL` 衝突）。

**框架的處理方式**（[OracleSchemaSyntax.cs](../../../src/Polhem.Db/Providers/Oracle/OracleSchemaSyntax.cs)）：

- 僅在 Oracle 上，`String`、`Time` 與 `Text` 欄位建為 **nullable**（不加 `NOT NULL`、不加 `DEFAULT ''`）。
- 「文字永不為 null」的契約在 C# 層守住：`ValueUtilities.CStr(null)` 回傳 `""`，故使用端仍只會看到空字串。
- `OracleTableSchemaProvider` 讀回這類欄位時報為 `AllowNull = false`，讓與定義的 schema diff 保持穩定。
- 明確的*非空*預設值在 Oracle 的 nullable 欄上仍是合法的非 null 字面值，故予以保留。
- `CLOB` / `BLOB` 在框架的 `CREATE TABLE` 形式下也不接受 inline 字面值 `DEFAULT`。

### 3.2 MySQL：`TEXT` / `BLOB` 不能有 `DEFAULT`

MySQL 禁止 `TEXT` / `BLOB` 欄位帶 `DEFAULT` 子句。因此 `AllowNull=false` 的 `Text` 欄位會輸出成 `LONGTEXT NOT NULL` 且**無預設值**（[MySqlSchemaSyntax.cs](../../../src/Polhem.Db/Providers/MySql/MySqlSchemaSyntax.cs)）——欄位維持 `NOT NULL`，但沒有 DB 端的 fallback 值。

**對 hand-written SQL 的後果：** 任何**省略**某個 `NOT NULL` `Text` 欄位的 `INSERT`，在 strict mode 下**只有 MySQL** 會失敗：

```
Field 'x' doesn't have a default value
```

同樣的 partial `INSERT` 在其他四個引擎會成功，因為它們的 `NOT NULL` 文字欄有隱式的 `DEFAULT ''`。框架自身的 CRUD 與 seed 一律列出每個欄位，故不受影響——會踩雷的是 **hand-written 原生 SQL**（測試 helper、seed 腳本、migration 片段）。

> **新增 `NOT NULL` `Text` 欄位時的規則：** 欄位維持 `NOT NULL`（**不要**為了繞過 MySQL 而改成 nullable），並確保每個 hand-written `INSERT` 都顯式提供值（空字串即可）。這與 §1 的框架原則一致；修正屬於 INSERT，不是欄位的 nullability。

---

## 4. 識別符引號與大小寫

| | 引號形式 | 大小寫行為 |
|---|---------|-----------|
| SQL Server | `[name]`（`]` → `]]`） | quoted 小寫 |
| PostgreSQL | `"name"`（`"` → `""`） | quoted 小寫 |
| MySQL | `` `name` `` | quoted 小寫；以表級 `COLLATE utf8mb4_0900_ai_ci` 做大小寫不敏感比對 |
| Oracle | `"NAME"`（`"` → `""`） | **quoted 大寫**——Oracle 保留字範圍很廣（`COMMENT`、`SIZE`、`LEVEL`、`SESSION`…），故所有識別符都加引號；adapter 折成大寫以對齊 Oracle 原生 unquoted 行為，讀回時再正規化回小寫 |
| SQLite | `"name"`（`"` → `""`） | quoted 小寫；`String`、`Text` 與 `Guid` 欄加 `COLLATE NOCASE` 做大小寫不敏感比對 |

完整的大小寫敏感性對照（識別符折疊 vs 資料比對）見 [database-naming-conventions.md](database-naming-conventions.md) §5。

---

## 5. AutoIncrement（自增）語法

`AutoIncrement` 在各引擎對應不同建構，且部分引擎要求與主鍵**內聯**在同一欄定義行：

| | 語法 | 需與 PK 內聯？ |
|---|------|--------------|
| SQL Server | `[int] IDENTITY(1,1)` | 否 |
| PostgreSQL | `GENERATED BY DEFAULT AS IDENTITY` | 否 |
| MySQL | `BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY` | **是** |
| Oracle | `NUMBER(19) GENERATED BY DEFAULT AS IDENTITY` | 否（PK 另外加） |
| SQLite | `INTEGER PRIMARY KEY AUTOINCREMENT` | **是**（無法用外部 PK 約束附加 `AUTOINCREMENT`） |

---

## 6. ALTER vs 重建資料表

當 schema 升級變更某欄位時，部分變更可用 `ALTER` 完成，其餘需重建資料表（建新表 + 複製 + 交換）。決策與各方言能力見 [database-schema-upgrade.md](database-schema-upgrade.md) §4。重點：

- **所有方言**在跨型別族的變更（例如文字改數值）與開關 AutoIncrement 時都會重建；新增、改名與索引變更以 `ALTER` 處理。
- **SQLite** 完全無法就地變更欄位（它的 `ALTER TABLE` 只能新增、改名與刪除欄位），所以任何欄位變更都是重建。
- **Oracle** 在文字欄跨越 LOB 邊界（`VARCHAR2` ↔ `CLOB`）時也會重建，因為 `ALTER ... MODIFY` 不接受這種變更。
- **Oracle** 的 `ALTER TABLE ... MODIFY` 對 nullability 必須**基於差異**：對已經 `NOT NULL` 的欄再次下 `NOT NULL` 會觸發 `ORA-01442`，故 adapter 只在實際變化時才帶 `NULL` / `NOT NULL` 提示。
- **MySQL** 對 `sys_rowid`（預設值 `UUID()` 是非確定性的）做 `ALTER ADD` 時分成三段語句，因為開啟 binary log 時，MySQL 不接受在既有資料表的 `ADD COLUMN` 使用這個預設值：先以空 GUID 新增欄位，再以 `UPDATE` 給每一筆既有資料列各自的 `UUID()`，最後還原預設值。
- 重建時的資料表改名也不同：`sp_rename`（SQL Server）vs `ALTER TABLE ... RENAME TO`（其他方言）。

---

## 7. 檢查清單：跨方言新增欄位

1. **依原則而非反射決定 nullability。** 文字／數值 → 保持 `AllowNull=false`（NOT NULL、預設 `''` / `0`）。只有真正的「未知／未設定」狀態才設 `AllowNull="true"`（例如 `DateTime` 到期時間、選填二進位）。
2. **更新每一個指向該表的 hand-written `INSERT`**，把新欄列進去——對 `NOT NULL` 的 `Text` 欄是**必須**的，因為 MySQL 不給它 DB 端預設值（§3.2）。框架自身的 CRUD/seed 已列出所有欄位。
3. **若欄位常態為空且需支援 Oracle**，要知道它在 Oracle 上會是實際 nullable（§3.1）；C# 層仍讀成空字串，故應用端不需改動。
4. **若在非文字欄設定 `DefaultValue`**，必須是該欄型別的純字面值（§2「明確的 `DefaultValue`」）。

---

## 參考

- 方言實作：`src/Polhem.Db/Providers/<Dialect>/<Dialect>SchemaSyntax.cs`、`…TableSchemaProvider.cs`。
- 各 provider 共用的方言無關規則（ALTER vs rebuild、narrowing 判定）：`src/Polhem.Db/Schema/AlterCompatibilityRules.cs`（SQLite 以 `src/Polhem.Db/Providers/Sqlite/SqliteAlterCompatibilityRules.cs` 取代 `GetKindForTypeChange`；Oracle 在 `OracleTableAlterCommandBuilder.GetExecutionKind` 加上 LOB 規則）。
- 欄位模型：[DbField.cs](../../../src/Polhem.Definition/Database/DbField.cs)。
- 相關文件：[database-naming-conventions.md](database-naming-conventions.md)、[database-schema-upgrade.md](database-schema-upgrade.md)、[src/Polhem.Db/README.zh-TW.md](../../../src/Polhem.Db/README.zh-TW.md)。
