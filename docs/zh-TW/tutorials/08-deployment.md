<!-- source: en/tutorials/08-deployment.md blob: 320556b9f67e5125b650d095393acac686b2a20f -->
# 部署：容器、主金鑰與 PostgreSQL

[English](../../en/tutorials/08-deployment.md)

約 40 分鐘 · 完整程式碼：[`samples/Tutorial/Step08`](../../../samples/Tutorial/Step08/)

> 讓網站離開開發環境。它被放進容器映像，從環境變數讀取主金鑰，並把資料存在 PostgreSQL 而不是 SQLite 檔案。定義完全不變：改變的只有網站在哪裡執行，以及它的設定指名哪個資料庫。

接續[第 7 章](07-front-ends.md)的網站。若想從這裡開始，請複製 `samples/Tutorial/Step07`。你需要附有 Compose 的 [Docker](https://docs.docker.com/get-started/get-docker/)。

## 1. 離開開發環境後有什麼不同

| | 開發 | 正式環境 |
|---|---|---|
| 主金鑰 | `Define/Master.key`，第一次執行時建立（`appsettings.Development.json`） | 環境變數 `POLHEM_MASTER_KEY` |
| 資料庫 | SQLite，專案旁的 `northwind.db` | PostgreSQL，在自己的容器裡 |
| 資料庫設定 | 專案裡的 `Define/DatabaseSettings.xml` | 映像之外的一個檔案，容器啟動時交給它 |

ASP.NET Core 映像以 `Production` 環境執行，所以網站在那裡不會讀取 `appsettings.Development.json`，而是向框架的預設來源 `POLHEM_MASTER_KEY` 要金鑰。

## 2. 註冊 PostgreSQL 驅動程式

框架不附資料庫驅動程式。加入 PostgreSQL 的：

```bash
dotnet add package Npgsql
```

在 `Program.cs` 裡把它註冊在 SQLite 旁邊。兩者都保留：每個資料庫用哪一個，由 `DatabaseSettings.xml` 決定。

[Program.cs](../../../samples/Tutorial/Step08/Program.cs#drivers "snippet")

## 3. 建置映像

在專案資料夾建立 `Dockerfile`：

[Dockerfile](../../../samples/Tutorial/Step08/Dockerfile "snippet")

- 第一階段發佈網站；第二階段以較小的 ASP.NET Core 映像、用非 root 的使用者執行它。
- `Define` 與 `Customize` 被複製到網站旁邊，網站會在它的內容根目錄 `/app` 找到它們。網站啟動時會把框架的預設定義加進 `Define`，所以這個資料夾歸該使用者所有。
- 從自己資料夾建置的專案，`PROJECT` 是 `.`。範例有設定它，因為範例從 Polhem repo 的根目錄建置。

以旁邊的 `Dockerfile.dockerignore`，把開發時產生的東西擋在映像之外：

[Dockerfile.dockerignore](../../../samples/Tutorial/Step08/Dockerfile.dockerignore "snippet")

開發用的主金鑰、SQLite 資料庫與正式環境的機密都不會進入映像。容器在啟動時才取得它的機密。

## 4. 正式環境的資料庫設定

正式環境指名另一個資料庫。建立 `deploy/DatabaseSettings.xml`：

[deploy/DatabaseSettings.example.xml](../../../samples/Tutorial/Step08/deploy/DatabaseSettings.example.xml "snippet")

- 一個 `DatabaseServer` 持有連線；三個資料庫項目指名它與一個資料庫。這裡三者都使用同一個 PostgreSQL 資料庫，就像之前那個 SQLite 檔案。
- `Host=db` 是下方 Compose 檔裡資料庫服務的名稱。
- 把資料庫密碼填進 `Password`，並讓這個檔案不進版本控制。網站會原樣讀取它，並記錄一則它未加密的警告；能加密它的 `ConfigEncryptionKey` 見[資料庫設定指南](../database/database-settings-guide.md#26-password-加密)。

範例以 `DatabaseSettings.example.xml` 提交這個檔案，密碼留空，並忽略真正的檔案。

## 5. 執行網站與它的資料庫

建立 `docker-compose.yml`：

[docker-compose.yml](../../../samples/Tutorial/Step08/docker-compose.yml "snippet")

- `db` 是 PostgreSQL。它的資料存在 `db-data` 資料卷裡，所以比容器活得久。
- `site` 從環境取得主金鑰，正式環境的資料庫設定則掛載在映像的 `Define/DatabaseSettings.xml` 上。
- 參考 Polhem 套件的應用程式，把範例的 `build` 區段換成 `build: .`。

Compose 會從旁邊的 `.env` 檔讀取 `POLHEM_MASTER_KEY` 與 `POSTGRES_PASSWORD`。建立它，並讓它不進版本控制：

```bash
echo "POLHEM_MASTER_KEY=$(openssl rand -base64 64 | tr -d '\n')" > .env
echo "POSTGRES_PASSWORD=<deploy/DatabaseSettings.xml 裡的密碼>" >> .env
```

主金鑰是以 Base64 表示的 64 個隨機位元組。把一份副本放在你保管其他機密的地方：網站每次啟動都需要同一把金鑰，同一個部署的每個主機也共用它。

建置映像、啟動資料庫，並在映像的容器裡執行資料庫指令。服務名稱之後的引數會交給網站，就像 `dotnet run --` 那樣：

```bash
docker compose build
docker compose up -d db
docker compose run --rm site db upgrade
POLHEM_ADMIN_PASSWORD='<一組密碼>' docker compose run --rm -e POLHEM_ADMIN_PASSWORD site db seed-admin --company northwind --company-name "Northwind Traders"
docker compose up -d site
```

第 5 章的角色與第 6 章的客製化代碼都是 SQL；在資料庫容器裡用 `psql` 執行：

```bash
docker compose exec -T db psql -U northwind -d northwind < roles.sql
docker compose exec -T db psql -U northwind -d northwind -c "UPDATE st_company SET customize_id = 'traders' WHERE sys_id = 'northwind'"
```

`roles.sql` 會把角色指派給 `clerk` 與 `viewer`；請先像第 5 章那樣以 `db seed-admin` 建立他們。

## 6. 試試看

開啟 <http://localhost:8080> 並登入。這就是前幾章的網站，現在跑在 PostgreSQL 上。儲存一個類別，再重建網站的容器：

```bash
docker compose up -d --force-recreate site
```

類別還在：資料存在資料庫裡，不在容器裡。

不帶金鑰啟動映像，它會立刻停止：

```bash
docker run --rm step08-site
```

它會回報 `POLHEM_MASTER_KEY` 沒有設定。（`step08-site` 是 Compose 為映像取的名稱；你的映像會以你的專案資料夾命名。）

網站的記錄裡有幾行在這裡是預期中的：

- 資料庫密碼沒有加密（第 4 節）。
- ASP.NET Core 把它的資料保護金鑰放在容器裡，所以重建容器後它們就不在了。網站有不只一個容器的部署，會設定一個它們共用的存放位置。
- 無法載入 `libgssapi_krb5.so.2`。Npgsql 會尋找 Kerberos 程式庫，而映像裡沒有它；密碼登入用不到它。

容器在 8080 埠提供純 HTTP。正式環境請把它放在負責終結 HTTPS 的反向代理或負載平衡器後面。

## 你完成了什麼

本系列的應用程式放進了容器，主金鑰來自環境，資料存在 PostgreSQL。表單、規則、權限與翻譯，仍是你在開發時寫下的同一份定義。

這個系列到此結束。[文件索引](../README.md)會帶你找到每個部分的參考文件：定義檔、資料庫設定、權限與客製化。
