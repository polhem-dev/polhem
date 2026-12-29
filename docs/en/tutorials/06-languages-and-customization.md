# Languages and Company Customization

[繁體中文](../../zh-TW/tutorials/06-languages-and-customization.md)

About 30 minutes · Complete code: [`samples/Tutorial/Step06`](../../../samples/Tutorial/Step06/)

> Translate the application into Traditional Chinese without touching a form schema, then let one company call its
> customers by another name. Both are definition files: language resources that sit beside the schemas, and a
> customization folder that holds only what one company changes.

You continue with the project of [chapter 5](05-permissions.md). To start here instead, copy
`samples/Tutorial/Step05` and set it up as that chapter describes.

## 1. Translate the menu

The captions in the definition files are the base text, in English. A **language resource** gives other text for one
language: a file per namespace in `Define/Language/{language}/`, each entry a key and its text. The site shows a
language's text where a resource has the key, and the base text everywhere else.

The menu's namespace is `Menu`, and its keys name the folders and entries of `MenuSettings.xml` by their `Id`. Create
`Define/Language/zh-TW/Menu.Language.xml`:

[Define/Language/zh-TW/Menu.Language.xml](../../../samples/Tutorial/Step06/Define/Language/zh-TW/Menu.Language.xml "snippet")

## 2. Translate the forms

A form's namespace is its `ProgId`. The keys follow the parts of the form schema:

| Key | Text of |
|-----|---------|
| `Schema.DisplayName` | The form's name |
| `Table.{TableName}.DisplayName` | A table of the form |
| `Field.{FieldName}.Caption` | A field's label |
| `Rule.{RuleId}.Message` | The message of a rule that fails on save |

Create `Define/Language/zh-TW/Category.Language.xml`:

[Define/Language/zh-TW/Category.Language.xml](../../../samples/Tutorial/Step06/Define/Language/zh-TW/Category.Language.xml "snippet")

`Supplier`, `Product`, `Customer` and `Order` get a file each, in the same way; copy them from
[`Step06/Define/Language/zh-TW`](../../../samples/Tutorial/Step06/Define/Language/zh-TW/). The order's file also
translates the four rule messages of chapter 4, by their `RuleId`.

The status options are not keys of their own. A field's options are translated as a whole, by a named option set in
the resource's `Enums`. Name it on the field with `LangEnumName`, in `Order.FormSchema.xml`:

[Order.FormSchema.xml](../../../samples/Tutorial/Step06/Define/FormSchema/Order.FormSchema.xml#status-total "snippet")

Then declare the set at the end of `Order.Language.xml`:

[Define/Language/zh-TW/Order.Language.xml](../../../samples/Tutorial/Step06/Define/Language/zh-TW/Order.Language.xml#status "snippet")

The `ListItems` of the field stay: they are the options in every language that has no `OrderStatus`.

The messages the business object writes in C#, such as the stock warning, are not in a definition, so a language
resource does not reach them.

## 3. Pick the language

Start the site:

```bash
dotnet run
```

The sign-in screen offers **English** and **繁體中文**. The choice belongs to the browser, and is made before signing
in. Pick 繁體中文 and sign in: the menu, the lists, the form captions, the status options and the rule messages are in
Chinese. Pick English and they are the base text again.

## 4. Give one company its own words

One customer of the application, Northwind Traders, sells through dealers and wants the customer field of an order to
say 經銷商 (dealer). The other companies keep 客戶.

A change for some companies, and not others, goes in the **customization layer**: a folder per customization code,
holding only the files that differ from `Define`. Turn it on in `Program.cs`:

[Program.cs](../../../samples/Tutorial/Step06/Program.cs#backend "snippet")

Then create `Customize/traders/Language/zh-TW/Order.Language.xml`, with only the two keys that change:

[Customize/traders/Language/zh-TW/Order.Language.xml](../../../samples/Tutorial/Step06/Customize/traders/Language/zh-TW/Order.Language.xml "snippet")

A language resource in the customization layer overrides key by key: every other caption of the order still comes
from `Define`, including ones you add there later.

A company uses a customization when its `customize_id` names the folder. Add a second company to compare, and give
`northwind` the code `traders`. Stop the site first:

```bash
dotnet run -- db seed-admin --company contoso --company-name Contoso
sqlite3 northwind.db "UPDATE st_company SET customize_id = 'traders' WHERE sys_id = 'northwind'"
dotnet run
```

The seed creates the company `contoso` with an administrator of its own, also named `admin`, whose password is the one
you enter here. An account belongs to one company, so this is not the `admin` of `northwind`. Several companies may share one code, which is how a group of companies gets the same customization.

## 5. Try it

Sign in to `northwind` in 繁體中文, open **訂單** and choose **新增**: the customer field says 經銷商. Sign out and sign in
to `contoso` with the password you gave its `admin`: the same field says 客戶. Both companies see every other caption the same.

Save the empty order in `northwind`. The rule message still says 客戶: it is another key, `Rule.customer_required.Message`,
and the customization did not change it. Add it to the customization's file to change it too.

## What you have

The application in two languages, with the text kept beside the definitions it translates, and a customization layer
where one company changes two captions without a copy of the rest. A customization can also replace a form's layout or
the menu, as whole files; the [customization guide](../definitions/customization.md) covers them.

The next chapter shows the same backend behind other front ends.
