<!-- source: en/tutorials/03-master-detail.md blob: b93d6f5e83dce0b49821ef385d0616d49dd49338 -->
# 主檔明細：訂單與它的明細

[English](../../en/tutorials/03-master-detail.md)

約 30 分鐘 · 完整程式碼：[`samples/Tutorial/Step03`](../../../samples/Tutorial/Step03/)

> 加上 `Customer` 與 `Order`。訂單有一個表頭與任意筆明細，每筆明細是一個產品、數量與價格。一個表單同時承載兩者，編輯畫面以表格顯示明細，訂單作為一個整體儲存。

接續[第 2 章](02-lookups.md)的專案。若想從這裡開始，請複製 `samples/Tutorial/Step02`，再依[第 1 章](01-backend-and-first-form.md)的說明執行它的 `db upgrade` 與 `db seed-admin` 指令。

## 1. 加上客戶

`Customer` 的欄位和 `Supplier` 相同，所以複製供應商的三個檔案，並把其中的 `Supplier` 改成 `Customer`、`ft_supplier` 改成 `ft_customer`。結果是
[`Customer.FormSchema.xml`](../../../samples/Tutorial/Step03/Define/FormSchema/Customer.FormSchema.xml)、
[`ft_customer.TableSchema.xml`](../../../samples/Tutorial/Step03/Define/TableSchema/company/ft_customer.TableSchema.xml) 與
[`Customer.FormLayout.xml`](../../../samples/Tutorial/Step03/Define/FormLayout/Customer.FormLayout.xml)。

## 2. 有兩個資料表的表單

到目前為止的表單都只有一個 `FormTable`。訂單有兩個：表頭與明細。建立 `Define/FormSchema/Order.FormSchema.xml`，先寫表頭：

[Order.FormSchema.xml](../../../samples/Tutorial/Step03/Define/FormSchema/Order.FormSchema.xml#master "snippet")

表頭和之前的表單一樣：一個編號、一個日期，以及一個客戶，查詢挑選方式和第 2 章挑選供應商相同。第一個 `FormTable` 是主檔資料表，它的 `TableName` 與 `ProgId` 相同。

明細是接在後面的第二個 `FormTable`：

[Order.FormSchema.xml](../../../samples/Tutorial/Step03/Define/FormSchema/Order.FormSchema.xml#detail "snippet")

- `sys_master_rowid` 把明細綁到它的訂單：它存放表頭的 `sys_rowid`。你新增明細時編輯畫面會填入它，後端會拒絕訂單不是正在儲存那一張的明細，讀取訂單的明細時也依它查詢。
- 明細查詢挑選產品的方式，和表頭挑選客戶相同。

包住兩個資料表的 `FormSchema` 元素在完整檔案
[`Order.FormSchema.xml`](../../../samples/Tutorial/Step03/Define/FormSchema/Order.FormSchema.xml) 裡。

表單的每個資料表各有自己的 `TableSchema`。表頭的
[`ft_order.TableSchema.xml`](../../../samples/Tutorial/Step03/Define/TableSchema/company/ft_order.TableSchema.xml)
和產品的類似。建立明細的資料表 `Define/TableSchema/company/ft_order_detail.TableSchema.xml`：

[Define/TableSchema/company/ft_order_detail.TableSchema.xml](../../../samples/Tutorial/Step03/Define/TableSchema/company/ft_order_detail.TableSchema.xml "snippet")

它沒有自己的唯一代碼，所以唯一索引只有每個資料表都有的那兩個。`fk_{0}_master` 讓讀取一張訂單的明細保持快速。

## 3. 以表格排出明細

表頭的版面和之前一樣是區段與欄位。明細放在區段之後的 `Details`。建立 `Define/FormLayout/Order.FormLayout.xml`：

[Define/FormLayout/Order.FormLayout.xml](../../../samples/Tutorial/Step03/Define/FormLayout/Order.FormLayout.xml "snippet")

`LayoutGrid` 指定表單的一個明細資料表，它的 `LayoutColumn` 依序是表格的欄。欄和欄位一樣可以設定 `ControlType`：產品欄是查詢挑選框，在儲存格內編輯。

## 4. 登記並建置

在 `Define/DbCategorySettings.xml` 的 `company` 類別加上三個資料表：

[Define/DbCategorySettings.xml](../../../samples/Tutorial/Step03/Define/DbCategorySettings.xml#company-tables "snippet")

在 `Define/MenuSettings.xml` 把客戶加到基本資料，並把訂單放進選單的新資料夾：

[Define/MenuSettings.xml](../../../samples/Tutorial/Step03/Define/MenuSettings.xml#menu "snippet")

在 `Define/ProgramSettings.xml` 登記這兩張表單，以及它們提供的動作：

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step03/Define/ProgramSettings.xml#programs "snippet")

建立資料表、讓 `Administrator` 角色可以使用新表單，再啟動網站：

```bash
dotnet run -- db upgrade
dotnet run -- db seed-admin --company northwind
dotnet run
```

## 5. 輸入一張訂單

在 **Master Data** 新增一個客戶。接著開啟 **Transactions** › **Orders**，選 **New**。輸入訂單編號、挑選客戶，並在 **Order Details** 表格加一筆明細：在產品儲存格挑選產品，再輸入數量與價格。以同樣方式加第二筆後儲存。

訂單與它的明細在同一個交易裡儲存：只要有一筆明細被拒絕，什麼都不會存。重新開啟訂單，明細都在；刪除訂單，它的明細也會一起刪除。

## 你完成了什麼

兩個選單資料夾裡有五個表單，其中一個是主檔明細表單，而且仍然沒有程式碼：後端一起讀寫這兩個資料表，因為表單結構說明它們屬於同一個表單。

到目前為止，每個表單的每個欄位都接受任何值。下一章加入規則，例如數量必須為正、明細金額由價格計算，以及第一段 C#：商業物件。
