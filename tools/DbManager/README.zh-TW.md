# Polhem.DbManager

[English](README.md)

[Polhem](https://github.com/polhem-dev/polhem) 框架的資料庫管理工具，以 .NET tool 形式發佈。依定義資料夾的描述建立、檢查與升級
資料庫，支援 SQL Server、PostgreSQL、MySQL、Oracle 與 SQLite，不需要應用程式專案。DefineEditor 的資料庫相關工作就是交給它執行。

## 執行

```bash
dotnet tool install --global Polhem.DbManager
polhem-db check --define ./Define
```

或不安裝、以指定版本執行一次：

```bash
dotnet tool exec Polhem.DbManager@<版號> -- upgrade --define ./Define
```

`--define` 指定定義資料夾，也就是放 `SystemSettings.xml` 的那一層；沒給時使用目前目錄。指令與選項見 `polhem-db --help`。

| 指令 | 作用 |
|------|------|
| `import` | 把資料夾內所有定義寫進 common 資料庫的 `st_define`，供從那裡讀取設定的主機使用（見下文）；`--dry-run` 只列出會變動的項目，`--replace-settings` 允許取代已存放且不同的設定，`--no-defaults` 不帶入框架的預設定義 |
| `create` | 建立 DatabaseSettings 中還不存在的資料庫；`--master-key-file` 指定的主金鑰檔不存在時一併建立 |
| `check` | 逐一連線 DatabaseSettings 中的每個資料庫 |
| `upgrade` | 建立或升級 DbCategorySettings 登記的資料表；`--table` 只處理指定的表，`--dry-run` 只列出陳述式 |
| `add-company-column` | 對缺少公司欄位的 company table schema，加上該欄與以它為首欄的唯一索引；`upgrade` 執行前會要求先做這一步。`--dry-run` 只列出 |
| `seed-admin` | 建立第一位管理者、一家公司，以及兩者之間的權限 |
| `rebuild-group-accounts` | 對每個有總公司的租戶，重新寫入其他公司資料庫裡總公司帳號的副本，例如搬移或還原資料庫之後 |
| `operator add`、`operator disable`、`operator reset` | 建立、停用部署維運帳號，或為它設定新密碼；密碼取自 `POLHEM_OPERATOR_PASSWORD` 或提示輸入 |

這些指令與應用程式 Server 以 `dotnet run -- db <指令>` 執行的相同，結束碼等細節見
[初始化新部署](https://github.com/polhem-dev/polhem/blob/main/docs/zh-TW/database/database-settings-guide.md#7-初始化新部署)。
工具讀取定義資料夾的方式與 Server 相同。主金鑰取自環境變數 `POLHEM_MASTER_KEY`、`--master-key-env` 指定的變數，或
`--master-key-file` 指定的檔案（相對路徑以 `--define` 為基準，與 Server 相同）；請指定 Server 所用的來源。變數沒有設定時，只有 SystemSettings 沒有任何加密金鑰
才能執行，否則會指出要設定哪個變數。主金鑰檔不存在時，只有 `create` 會建立，方式與 Server 相同：產生新金鑰，寫入只有擁有者能讀的
檔案，並輸出檔案路徑（不會印出金鑰本身）。其他指令遇到缺少金鑰檔會失敗，避免路徑打錯時多留下一把金鑰。

使用相對路徑的 SQLite 項目會被拒絕：相對路徑以開啟它的程序的工作目錄解析，對應用程式而言是 Server 的目錄，工具會用到
另一個檔案。請改用絕對路徑、`|DataDirectory|` 底下的路徑（工具與 Server 的 `AddPolhemBackend` 一樣，把它解析為存放定義資料夾的那個資料夾），
或在 Server 專案執行 `db` 子指令。詳見
[SQLite 檔案路徑](https://github.com/polhem-dev/polhem/blob/main/docs/zh-TW/database/database-settings-guide.md#27-sqlite-檔案路徑)。

## 設定放在 common 資料庫

後端主機從 common 資料庫讀取設定時，替工具設定與主機相同的兩個環境變數：`Polhem__CommonDatabase__DatabaseType` 與
`Polhem__CommonDatabase__ConnectionString`。指令就改讀該資料庫中存放的設定；`--define` 只用來決定相對路徑的主金鑰檔與
`|DataDirectory|` 以哪個資料夾為基準。主機若在設定中指定主金鑰來源（`Polhem__MasterKeySource__Type`、`__Value`、
`__AutoCreate`），也替工具設定這些變數，且不要給任何 `--master-key-*` 選項，工具就會以相同的方式讀取金鑰。相對路徑的 `Value` 以 `--define`
為基準（沒給時是目前目錄），所以請指定主機的定義資料夾或使用絕對路徑。`AutoCreate` 只對 `create` 有效，其他指令遇到缺少金鑰檔會失敗。

`import` 負責把設定放進去。它把 `--define` 指定資料夾中的 `SystemSettings.xml`、`DatabaseSettings.xml` 與其他所有定義寫入，
資料夾沒有的定義以框架的預設定義補上；common 資料庫與其中的 `st_define`、`st_cache_notify` 資料表不存在時一併建立。
已存放的定義與資料夾不同時會被取代，執行中的主機會重新載入（只在啟動時讀取的設定要重新啟動才生效，主機會記錄警告指出是哪一項）；
資料夾沒有的定義則保留不動。檔名與自身的 ProgId、layout id、資料表名稱或語系不一致的定義會被拒絕，因為主機會用兩者查找。已存放的設定與資料夾不同時，除非加上 `--replace-settings` 否則不取代，且整次匯入不寫入任何資料：
其他環境的資料夾會讓每台主機改用那個環境的資料庫與金鑰。設定的拒絕條件與主機相同：
`common` 資料庫項目（主機以自己的設定補上）、`IsDebugMode` 或 `AllowedTypeNamespaces` 的值（取自各主機的 `Polhem:Security`
區段），以及主金鑰來源。設定照原樣存放，加密的金鑰與 `enc:` 密碼維持加密，`import` 不需要主金鑰。寫入 `st_define`
決定每台主機載入什麼，只能由具備部署權限的人執行。資料庫伺服器或項目的密碼沒有以 `enc:` 加密時，`import` 會逐一警告：
這些密碼會照原樣存放，能讀 common 資料庫的人都看得到。

首次部署在設定好環境變數後依序執行：

```bash
polhem-db import --define ./Define
polhem-db create
polhem-db upgrade
polhem-db seed-admin --company <代號>
```

`CommonConfiguration.IsMultiTenant` 為 true 時，建立新公司還必須加上 `--tenant <代號>`。

主機如何讀取存放的設定，見
[多台主機共用設定](https://github.com/polhem-dev/polhem/blob/main/src/Polhem.Hosting/README.zh-TW.md#多台主機共用設定)。

工具會重新散佈資料庫驅動，各驅動的授權列在 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
