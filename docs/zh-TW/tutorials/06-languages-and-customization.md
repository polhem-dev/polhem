<!-- source: en/tutorials/06-languages-and-customization.md blob: a7f0f676b248c3817e3185426f7779b652be2231 -->
# 多語系與公司客製化

[English](../../en/tutorials/06-languages-and-customization.md)

約 30 分鐘 · 完整程式碼：[`samples/Tutorial/Step06`](../../../samples/Tutorial/Step06/)

> 不動任何表單結構描述，把應用程式翻譯成繁體中文，再讓其中一家公司用另一個名稱稱呼它的客戶。兩者都是定義檔：放在結構描述旁邊的語系資源，以及只放一家公司所改內容的客製化資料夾。

接續[第 5 章](05-permissions.md)的專案。若想從這裡開始，請複製 `samples/Tutorial/Step05`，並依該章的說明設定。

## 1. 翻譯選單

定義檔裡的標題是基礎文字，以英文撰寫。**語系資源**（language resource）為某個語言提供其他文字：`Define/Language/{語言}/` 底下每個命名空間一個檔案，每一筆是一個鍵與它的文字。資源裡有這個鍵的地方，網站顯示該語言的文字，其他地方顯示基礎文字。

選單的命名空間是 `Menu`，它的鍵以 `Id` 指出 `MenuSettings.xml` 的資料夾與項目。建立 `Define/Language/zh-TW/Menu.Language.xml`：

[Define/Language/zh-TW/Menu.Language.xml](../../../samples/Tutorial/Step06/Define/Language/zh-TW/Menu.Language.xml "snippet")

## 2. 翻譯表單

表單的命名空間是它的 `ProgId`。鍵依照表單結構描述的各個部分：

| 鍵 | 對應的文字 |
|----|-----------|
| `Schema.DisplayName` | 表單的名稱 |
| `Table.{TableName}.DisplayName` | 表單的某個資料表 |
| `Field.{FieldName}.Caption` | 欄位的標籤 |
| `Rule.{RuleId}.Message` | 儲存時規則不成立所顯示的訊息 |

建立 `Define/Language/zh-TW/Category.Language.xml`：

[Define/Language/zh-TW/Category.Language.xml](../../../samples/Tutorial/Step06/Define/Language/zh-TW/Category.Language.xml "snippet")

`Supplier`、`Product`、`Customer` 與 `Order` 依同樣方式各有一個檔案；請從 [`Step06/Define/Language/zh-TW`](../../../samples/Tutorial/Step06/Define/Language/zh-TW/) 複製。訂單的檔案也以 `RuleId` 翻譯了第 4 章的四則規則訊息。

狀態的選項沒有自己的鍵。欄位的選項是整組翻譯的，由資源 `Enums` 裡具名的選項集提供。在 `Order.FormSchema.xml` 的欄位上以 `LangEnumName` 指名它：

[Order.FormSchema.xml](../../../samples/Tutorial/Step06/Define/FormSchema/Order.FormSchema.xml#status-total "snippet")

再在 `Order.Language.xml` 的最後宣告這個選項集：

[Define/Language/zh-TW/Order.Language.xml](../../../samples/Tutorial/Step06/Define/Language/zh-TW/Order.Language.xml#status "snippet")

欄位的 `ListItems` 保留不動：在沒有 `OrderStatus` 的語言裡，選項就是它們。

業務物件以 C# 寫出的訊息（例如庫存警告）不在定義裡，所以語系資源翻譯不到它們。

## 3. 選擇語言

啟動網站：

```bash
dotnet run
```

登入畫面提供 **English** 與 **繁體中文**。這個選擇屬於瀏覽器，要在登入前決定。選擇繁體中文後登入：選單、清單、表單標題、狀態選項與規則訊息都是中文。選擇 English 則回到基礎文字。

## 4. 讓一家公司使用自己的用語

應用程式的一位客戶 Northwind Traders 透過經銷商銷售，希望訂單的客戶欄位顯示「經銷商」。其他公司仍維持「客戶」。

只針對部分公司的變更放在**客製化層**：每個客製化代碼一個資料夾，只放與 `Define` 不同的檔案。在 `Program.cs` 啟用它：

[Program.cs](../../../samples/Tutorial/Step06/Program.cs#backend "snippet")

接著建立 `Customize/traders/Language/zh-TW/Order.Language.xml`，只放要改的兩個鍵：

[Customize/traders/Language/zh-TW/Order.Language.xml](../../../samples/Tutorial/Step06/Customize/traders/Language/zh-TW/Order.Language.xml "snippet")

客製化層的語系資源逐鍵覆寫：訂單的其他標題仍來自 `Define`，包括你之後才在那裡加入的標題。

公司的 `customize_id` 指名這個資料夾時，公司就會使用這份客製化。加入第二家公司來比較，並把代碼 `traders` 給 `northwind`。先停止網站：

```bash
dotnet run -- db seed-admin --company contoso --company-name Contoso
sqlite3 northwind.db "UPDATE st_company SET customize_id = 'traders' WHERE sys_id = 'northwind'"
dotnet run
```

seed 會建立公司 `contoso` 與它自己的管理員，名稱同樣是 `admin`，密碼是你在這裡輸入的那一組。一個帳號只屬於一家公司，所以這不是 `northwind` 的 `admin`。多家公司可以共用同一個代碼，一組公司就是這樣取得相同的客製化。

## 5. 試試看

以繁體中文登入 `northwind`，開啟 **訂單** 並選擇 **新增**：客戶欄位顯示「經銷商」。登出後，以你給 `contoso` 的 `admin` 設定的密碼登入 `contoso`：同一個欄位顯示「客戶」。兩家公司看到的其他標題都相同。

在 `northwind` 儲存空白的訂單。規則訊息仍寫著「客戶」：那是另一個鍵 `Rule.customer_required.Message`，客製化沒有改它。把它也加進客製化的檔案，就能一起改掉。

## 你完成了什麼

兩種語言的應用程式，文字放在它所翻譯的定義旁邊；以及一個客製化層，讓一家公司改掉兩個標題，而不必複製其餘部分。客製化也能以整個檔案取代表單的版面或選單，詳見[客製化指南](../definitions/customization.md)。

下一章把同一個後端放到其他前端後面。
