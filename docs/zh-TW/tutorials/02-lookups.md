<!-- source: en/tutorials/02-lookups.md blob: 29e52c72a2b5782debd227d7414b27a72d8f22be -->
# 查詢挑選：產品、供應商與類別

[English](../../en/tutorials/02-lookups.md)

約 20 分鐘 · 完整程式碼：[`samples/Tutorial/Step02`](../../../samples/Tutorial/Step02/)

> 加上 `Supplier` 與 `Product`。產品參照它的供應商與類別：編輯畫面在視窗裡查詢挑選它們，清單顯示它們的名稱，全程不寫程式。

接續[第 1 章](01-backend-and-first-form.md)的專案。若想從這裡開始，請複製 `samples/Tutorial/Step01`，再依第 1 章的說明執行它的 `db upgrade` 與 `db seed-admin` 指令。

## 1. 加上供應商

`Supplier` 和 `Category` 一樣是表單，只是欄位比較多。建立它的三個檔案，`Define/FormSchema/Supplier.FormSchema.xml` 的欄位如下：

[Define/FormSchema/Supplier.FormSchema.xml](../../../samples/Tutorial/Step02/Define/FormSchema/Supplier.FormSchema.xml#fields "snippet")

完整檔案在本章的程式碼裡：
[`Supplier.FormSchema.xml`](../../../samples/Tutorial/Step02/Define/FormSchema/Supplier.FormSchema.xml)、
[`ft_supplier.TableSchema.xml`](../../../samples/Tutorial/Step02/Define/TableSchema/company/ft_supplier.TableSchema.xml) 與
[`Supplier.FormLayout.xml`](../../../samples/Tutorial/Step02/Define/FormLayout/Supplier.FormLayout.xml)。資料表為表單的每個欄位各有一個欄位，外加 `sys_company_id`，和 `ft_category` 一樣。

## 2. 加上產品與它的關聯

產品要記錄它屬於哪個供應商、哪個類別。建立 `Define/FormSchema/Product.FormSchema.xml`：

[Define/FormSchema/Product.FormSchema.xml](../../../samples/Tutorial/Step02/Define/FormSchema/Product.FormSchema.xml "snippet")

看其中一個關聯，供應商：

[Product.FormSchema.xml](../../../samples/Tutorial/Step02/Define/FormSchema/Product.FormSchema.xml#supplier "snippet")

- `supplier_rowid` 存放供應商的 `sys_rowid`。`RelationProgId="Supplier"` 說明它指向哪個表單。
- 每個 `FieldMapping` 把供應商的一個欄位（`SourceField`）複製到產品的一個欄位（`DestinationField`）：使用者挑選供應商時，`ref_supplier_id` 與 `ref_supplier_name` 取得它的代碼與名稱。
- `Type="RelationField"` 標示這兩個欄位是借來的。它們沒有資料表欄位：每次讀取產品時，框架都會關聯供應商並從它填入。修改供應商名稱，每個產品都會顯示新名稱。

`ListFields` 列出 `ref_supplier_name` 與 `ref_category_name`，所以產品清單顯示的是名稱，而不是資料列識別。

資料表只存放關聯的資料列識別。建立 `Define/TableSchema/company/ft_product.TableSchema.xml`：

[Define/TableSchema/company/ft_product.TableSchema.xml](../../../samples/Tutorial/Step02/Define/TableSchema/company/ft_product.TableSchema.xml "snippet")

兩個 `fk_` 索引讓關聯查詢保持快速。它們是一般索引，不是外鍵條件約束。

## 3. 排出查詢挑選欄位

在版面裡，關聯欄位會變成查詢挑選框。建立 `Define/FormLayout/Product.FormLayout.xml`，欄位如下：

[Define/FormLayout/Product.FormLayout.xml](../../../samples/Tutorial/Step02/Define/FormLayout/Product.FormLayout.xml#fields "snippet")

`ControlType="ButtonEdit"` 畫出一個帶搜尋按鈕的框，按鈕開啟查詢挑選視窗，列出供應商 `LookupFields` 的欄位。`DisplayFields` 是挑選供應商後框裡顯示的內容：它的代碼與名稱。完整檔案是
[`Product.FormLayout.xml`](../../../samples/Tutorial/Step02/Define/FormLayout/Product.FormLayout.xml)。

## 4. 登記並建置

在 `Define/DbCategorySettings.xml` 的 `company` 類別加上兩個資料表：

[Define/DbCategorySettings.xml](../../../samples/Tutorial/Step02/Define/DbCategorySettings.xml#company-tables "snippet")

並在 `Define/MenuSettings.xml` 的選單加上兩個表單：

[Define/MenuSettings.xml](../../../samples/Tutorial/Step02/Define/MenuSettings.xml#menu "snippet")

在 `Define/ProgramSettings.xml` 登記這兩張表單，以及它們提供的動作：

[Define/ProgramSettings.xml](../../../samples/Tutorial/Step02/Define/ProgramSettings.xml#programs "snippet")

建立資料表、讓 `Administrator` 角色可以使用新表單，再啟動網站：

```bash
dotnet run -- db upgrade
dotnet run -- db seed-admin --company northwind
dotnet run
```

## 5. 試試看

登入並新增一個供應商。接著開啟 **Products**，選 **New**，按下 **Supplier** 的搜尋按鈕：查詢挑選視窗列出供應商。挑一個，以同樣方式挑一個類別，輸入價格後儲存。產品清單顯示供應商與類別的名稱。

再次開啟供應商，修改名稱後儲存。產品清單顯示新名稱：它從未被複製進產品。

## 你完成了什麼

三個表單，其中一個參照另外兩個，而且仍然沒有程式碼。查詢挑選視窗、關聯查詢與清單裡的名稱，全都來自 `RelationProgId` 與它的欄位對應。

下一章加入有明細的表單：訂單，以及它包含的產品。
