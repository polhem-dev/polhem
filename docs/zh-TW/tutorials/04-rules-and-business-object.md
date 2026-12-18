<!-- source: en/tutorials/04-rules-and-business-object.md blob: e6e27f1eef741248871ca4b2441a2ff76ae97f8d -->
# 規則與第一個業務物件

[English](../../en/tutorials/04-rules-and-business-object.md)

約 40 分鐘 · 完整程式碼：[`samples/Tutorial/Step04`](../../../samples/Tutorial/Step04/)

> 為訂單加上規則。明細計算自己的金額，訂單計算總額；訂單必須有客戶、至少一筆明細；挑選產品時帶入它的單價。大部分都宣告在表單結構描述裡。需要資料庫的部分，也就是訂單編號、狀態與庫存警告，則寫進應用程式的第一個 C# 類別：業務物件（business object）。

接續[第 3 章](03-master-detail.md)的專案。若想從這裡開始，請複製 `samples/Tutorial/Step03`，再依[第 1 章](01-backend-and-first-form.md)的說明執行它的 `db upgrade` 與 `db seed-admin` 指令。

## 1. 計算欄位

明細的金額是數量乘以單價，再扣掉折扣。把 `Define/FormSchema/Order.FormSchema.xml` 裡 `OrderDetail` 資料表的最後幾個欄位換成：

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#amount "snippet")

- `ValueExpression` 讓 `amount` 成為計算欄位。運算式使用同一列的其他欄位名稱，語法是 C# 的子集：[運算式與規則](../definitions/expression-rules.md#運算式語法)列出它接受的寫法。
- `NumberKind` 說明欄位存的是哪一種數字，決定它怎麼進位：`Amount` 進位到兩位小數，`UnitPrice` 保留完整精度。
- `ReadOnly="true"` 讓使用者無法直接改寫它。

訂單把它的明細加總起來。在 `Order` 資料表的最後、客戶之後加上兩個欄位：

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#status-total "snippet")

- `Sum(OrderDetail.amount)` 加總明細表的一個欄位，明細表以它 `FormTable` 的 `TableName` 指名。每筆明細先進位再相加，所以總額一定等於各筆明細顯示的金額之和。
- `status` 是下拉選單：`ListItems` 是它的選項，`DefaultValue` 是新訂單的值。第 4 節會說明哪些狀態變更是允許的。

新訂單應該以今天為訂單日期。為 `order_date` 加上預設值運算式：

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#order-date "snippet")

編輯畫面會在你輸入時就計算這些欄位，所以金額立刻看得到。那只是預覽：訂單儲存時，後端會依定義重新計算並存入自己的結果，不論用戶端送來什麼。

## 2. 驗證規則

規則是表單儲存前必須成立的條件。在表單結構描述的 `Tables` 之後加上規則：

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#rules "snippet")

- `Condition` 不成立時，儲存會中止，使用者看到 `Message`。
- 沒有 `TargetTable` 的規則檢查訂單本身。`Count(OrderDetail) > 0` 是訂單的明細筆數。
- 帶 `TargetTable="OrderDetail"` 的規則逐筆檢查每一筆明細。
- 在 XML 裡，`>` 要寫成 `&gt;`。

## 3. 儲存新的欄位

計算欄位與狀態會跟著訂單一起儲存。把欄位加進 `Define/TableSchema/company/ft_order.TableSchema.xml`：

[ft_order.TableSchema.xml](../../../samples/Tutorial/Step04/Define/TableSchema/company/ft_order.TableSchema.xml#new-columns "snippet")

以及 `Define/TableSchema/company/ft_order_detail.TableSchema.xml`：

[ft_order_detail.TableSchema.xml](../../../samples/Tutorial/Step04/Define/TableSchema/company/ft_order_detail.TableSchema.xml#new-columns "snippet")

在編輯畫面顯示狀態與總額，放在 `Define/FormLayout/Order.FormLayout.xml` 的客戶之後：

[Order.FormLayout.xml](../../../samples/Tutorial/Step04/Define/FormLayout/Order.FormLayout.xml#status-total "snippet")

並把金額放在表格的最後一欄：

[Order.FormLayout.xml](../../../samples/Tutorial/Step04/Define/FormLayout/Order.FormLayout.xml#amount "snippet")

## 4. 用業務物件處理需要資料庫的規則

有些規則寫不成運算式，因為它們需要眼前這張訂單以外的資料：

- **訂單編號**要接續已經存在的編號：`ORD-202612-001`，接著是 `ORD-202612-002`。
- **狀態**一次只能前進一步，草稿到確認再到出貨，而已確認訂單的明細不能再改。變更是否允許取決於變更前存著的狀態，而不是正要儲存的狀態。

這些規則放進**業務物件**：後端在每次呼叫表單時執行的類別。每個表單都有一個；到目前為止都由框架自己的 `FormBusinessObject` 處理。訂單要有它自己的子類別。

### 儲存庫

業務物件放規則，不放 SQL。查詢寫在表單的**儲存庫**（repository）裡，框架本來就為每個表單建立一個，用來讀寫它。在 `Repositories/IOrderRepository.cs` 宣告訂單自己的查詢：

[Repositories/IOrderRepository.cs](../../../samples/Tutorial/Step04/Repositories/IOrderRepository.cs#interface "snippet")

並在 `Repositories/OrderRepository.cs` 實作：

[Repositories/OrderRepository.cs](../../../samples/Tutorial/Step04/Repositories/OrderRepository.cs#queries "snippet")

- `DataFormRepository` 是框架依表單結構描述建出的儲存庫。子類別保留它的全部功能，只增加查詢。
- `{0}` 是參數：`DbCommandSpec` 把值另外傳給資料庫，絕不放進 SQL 文字裡。
- `{@CompanyId}` 是登入使用者的公司。多家公司可以共用一個資料庫，所以每個查詢都要指明公司，而框架會拒絕在公司資料表上漏掉它的查詢。
- 這裡沒有指定資料庫：由表單結構描述的 `CategoryId="company"` 決定儲存庫開啟哪個資料庫。

完整檔案（含第 5 節用到的庫存查詢）是
[`OrderRepository.cs`](../../../samples/Tutorial/Step04/Repositories/OrderRepository.cs)。

### 業務物件

建立 `BusinessObjects/OrderBO.cs`。類別一開始是建構函式，以及取得儲存庫的方法：

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#class "snippet")

框架在每次呼叫時建立業務物件，並把這些參數傳給建構函式，所以保持原樣即可。`CreateFormRepository` 以這個表單自己的介面傳回它的儲存庫。

`DoBeforeSave` 在訂單寫入之前執行：

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#before-save "snippet")

`base.DoBeforeSave` 先執行：它計算欄位並檢查表單結構描述的規則。接著新訂單取得編號，已存在的訂單則檢查狀態變更。`DataSet` 裝著送來的訂單：`Order` 資料表與它的那一列、`OrderDetail` 資料表與各筆明細，每一列都標記為新增、修改、刪除或未變更。

編號接續當月最大的編號：

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#order-number "snippet")

狀態檢查讀出存著的狀態，與正要儲存的狀態比較：

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#status "snippet")

`UserMessageException` 會中止儲存，使用者看到它的訊息。訊息原樣呈現給使用者，所以要用使用者的語言說明哪裡不對。其他例外則顯示為內部錯誤。

> 為什麼不寫成規則？規則讀的是用戶端送來的訂單。任何可以儲存訂單的人都能送出任意狀態，所以一定要成立的檢查得讀取已儲存的資料。[規則可以信任什麼](../definitions/expression-rules.md#規則可以信任什麼)說明了兩者的差別。

### 登記

框架從登記各個表單的 `Define/ProgramSettings.xml` 找到表單的業務物件與儲存庫。為 `Order` 這一筆指定它的兩個類別：

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step04/Define/ProgramSettings.xml#programs "snippet")

- `BusinessObject` 與 `Repository` 是完整型別名稱，後面接組件名稱。專案是 `Northwind.csproj`，所以組件是 `Northwind`。
- 沒有指定它們的表單（例如 `Category`）沿用框架自己的類別。
- 表單與它的動作都沒有變，所以 `Administrator` 角色不需要新的授權。

## 5. 欄位變更時詢問伺服器

挑選產品時，應該把它的單價帶進明細。欄位對應可以複製產品的欄位，但單價不在查詢挑選視窗裡，編輯畫面沒有這個值，所以改問伺服器。修改明細的產品欄位：

[Order.FormSchema.xml](../../../samples/Tutorial/Step04/Define/FormSchema/Order.FormSchema.xml#product "snippet")

- `ValueChangeCallback="true"` 讓編輯畫面在欄位變更時呼叫業務物件的 `FieldValueChange`，並寫回它傳回的值。
- 對關聯欄位，框架的 `FieldValueChange` 會讀取產品並傳回每個欄位對應，包括 `unit_price`。`LookupOnly="true"` 讓這個對應只在挑選產品時使用：之後重新讀取的訂單保留明細上存著的單價，而不是產品當天的價格。

`quantity` 也有 `ValueChangeCallback`（第 1 節）。業務物件用它在明細訂購量超過庫存時發出警告：

[BusinessObjects/OrderBO.cs](../../../samples/Tutorial/Step04/BusinessObjects/OrderBO.cs#value-change "snippet")

警告不是錯誤：編輯畫面會連同欄位名稱顯示它，訂單仍然可以儲存。

## 6. 試試看

建立新的欄位並啟動網站：

```bash
dotnet run -- db upgrade
dotnet run
```

`db upgrade` 為 `ft_order` 加上 `status` 與 `total_amount`，為 `ft_order_detail` 加上 `amount`。第 3 章存的訂單保留原有資料，新欄位一開始是空的，下次編輯這類訂單時請為它選一個狀態。

為一個產品設定單價，以及 10 個庫存。接著開啟 **Transactions** › **Orders**，選 **New**：

1. 日期是今天，狀態是 Draft。直接儲存：訂單需要客戶。
2. 挑選客戶後再儲存：訂單需要明細。
3. 新增一筆明細並挑選產品。它的單價出現在明細裡。
4. 輸入數量 12。明細警告庫存只有 10，金額與總額隨之更新。
5. 訂單編號留白並儲存。清單顯示這張訂單，編號類似 `ORD-202612-001`。
6. 編輯這張訂單，把狀態設為 Shipped 並儲存：訂單不能跳過 Confirmed。

訂單與它的明細在同一個資料庫交易裡儲存：只要有一筆明細寫入失敗，訂單也不會寫入。刪除訂單會一併刪除它的明細。

## 你完成了什麼

應用程式的前兩個 C# 類別，旁邊的定義檔依然做了大部分的事。表單結構描述放只讀取訂單本身的規則；業務物件放需要讀取資料庫的規則；儲存庫放 SQL。

`admin` 仍是唯一的使用者，它的 `Administrator` 角色持有所有動作。下一章加入擁有自己角色的使用者：一個輸入訂單的助理，以及一個只能讀取訂單的帳號。
