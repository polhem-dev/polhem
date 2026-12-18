# 從零打造 Northwind — 完整程式碼

[English](README.md) | **繁體中文**

[從零打造 Northwind](../../docs/zh-TW/tutorials/README.md) 教學每一章的完整程式碼。每個資料夾都是該章結束時的完整應用程式，而不是該章的異動。

| 資料夾 | 章節 |
|--------|------|
| [`Step01`](Step01/) | [1. 後端與第一個表單](../../docs/zh-TW/tutorials/01-backend-and-first-form.md) |
| [`Step02`](Step02/) | [2. 查詢挑選](../../docs/zh-TW/tutorials/02-lookups.md) |
| [`Step03`](Step03/) | [3. 主檔明細](../../docs/zh-TW/tutorials/03-master-detail.md) |
| [`Step04`](Step04/) | [4. 規則與第一個業務物件](../../docs/zh-TW/tutorials/04-rules-and-business-object.md) |
| [`Step05`](Step05/) | [5. 權限](../../docs/zh-TW/tutorials/05-permissions.md) |
| [`Step06`](Step06/) | [6. 多語系與公司客製化](../../docs/zh-TW/tutorials/06-languages-and-customization.md) |
| [`Step07`](Step07/)、[`Step07.Desktop`](Step07.Desktop/) | [7. 一個後端，兩個前端](../../docs/zh-TW/tutorials/07-front-ends.md) |
| [`Step08`](Step08/) | [8. 部署](../../docs/zh-TW/tutorials/08-deployment.md) |

## 執行一章

在該章的資料夾裡：

```bash
dotnet run -- db upgrade
dotnet run -- db seed-admin --company northwind --company-name "Northwind Traders"
dotnet run
```

接著開啟 <http://localhost:5180>，以 `admin` 登入公司 `northwind`。`seed-admin` 會詢問密碼，或從 `POLHEM_ADMIN_PASSWORD` 讀取。第一次執行會把框架的預設定義寫進 `Define/`、主金鑰寫到 `Define/Master.key`、資料庫寫到 `northwind.db`；它們都不進版本控制。

從 `Step05` 起，各章還會加入使用者、角色或公司設定；指令列在該章裡。

## 建置

```bash
dotnet build samples/Tutorial/Tutorial.slnx
```

各章參考 `src/` 下的 Polhem 專案而不是套件，所以會以教學所說明的原始碼建置。你自己的應用程式則參考套件，如第 1 章所示。CI 會建置每一章。
