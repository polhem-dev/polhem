# Polhem.Hosting.ExternalSignIn

> Polhem 後端的部署維運人員透過 OpenID Connect 的外部登入，用於 ASP.NET Core 宿主。

[English](README.md)

## 架構定位

- **層級**：組合根（ASP.NET Core）
- **在相依圖中的位置**：見[專案相依性全景圖](../../docs/zh-TW/architecture/dependency-map.md)。
- 登入規則在 `Polhem.Business`，以 `IExternalSignInService` 為界；此套件以 `Polhem.OAuth2.AspNetCore` 實作該介面。
  外部登入做什麼、不做什麼，見[權限與授權指南第三部分](../../docs/zh-TW/security/permission-authorization.md#維運人員的外部登入)。

## 目標框架

- `net10.0`

## 設定

```csharp
builder.Services.AddPolhemExternalSignIn(options =>
{
    // The address browsers reach this host at.
    options.PublicBaseUrl = "https://erp.example.com";

    // Where a front end takes the one-time code.
    options.ReturnUrls.Add("https://erp.example.com/operator/sign-in");
});

var app = builder.Build();
app.MapPolhemExternalSignIn();
```

`/operator/sign-in` 是 Blazor Server 外殼的維運頁面，由它自己接收代碼。網站與後端在不同宿主時，這裡仍是後端的設定，
`ReturnUrls` 則填網站的位址。

開發時不使用 https 的話，`PublicBaseUrl` 可以是 `http://localhost:5300`，提供者接受它作為重新導向位址。這時返回位址必須是
`http://127.0.0.1/operator/sign-in`（可對應任何連接埠），並以 `127.0.0.1` 開啟網站。

接著：

1. **為部署設定「設定加密金鑰」。** 用戶端密鑰以它加密；沒有金鑰時會拒絕儲存提供者。
2. **以 `db upgrade` 更新 common 資料庫**，建立 `st_identity_provider` 與 `st_operator_identity`。既有部署還要把這兩個資料表
   加進自己的 `DbCategorySettings.xml`。
3. **在提供者註冊應用程式**，類型為網頁應用程式，重新導向位址為 `{PublicBaseUrl}/auth/external/callback`，維運
   主控台的**登入提供者**頁會顯示它。提供者必須回傳 ID token。
4. **新增提供者**：由已登入的維運人員在該頁新增，或呼叫 `SaveIdentityProvider`，填入代號、名稱、位址、用戶端代號與用戶端
   密鑰。Microsoft Entra ID 以單一組織設定：該頁要求填入目錄（租用戶）識別碼，位址為
   `https://login.microsoftonline.com/{directory id}/v2.0`；`common` 這類共用位址會被拒絕。

## 從前端呼叫

1. 呼叫 `ListSignInProviders`，為每個提供者顯示一顆按鈕。
2. 產生隨機的 verifier 並保存，在瀏覽器開啟 `StartUrl`，帶上 `provider`、`return_url` 與 `code_challenge`（verifier 的 SHA-256，
   以 base64url 編碼）。
3. 瀏覽器回到返回位址時帶著 `code`；登入失敗時則帶 `error`。
4. 以提供者、代碼與 verifier 呼叫 `OperatorExternalLogin`。結果帶有 `LinkTicket` 時沒有 session：請使用者輸入維運帳號與密碼，
   再以該票券與同一個 verifier 呼叫 `LinkOperatorIdentity`。

`Polhem.Api.Client` 的 `SystemApiConnector` 對每個呼叫都有對應方法。桌面應用程式註冊 loopback 返回位址
`http://127.0.0.1/path`，可對應任何連接埠。

## 在多台伺服器上執行

同一次登入的開始、回呼與兌換可能落在不同伺服器，因此它們必須共用：

- 在 `AddPolhemExternalSignIn` 之前註冊的 `IDistributedCache`。沒有註冊時，代碼與票券存在各行程的記憶體。
- ASP.NET Core Data Protection 金鑰，用來保護登入進行中的 cookie，以及快取中的代碼與票券。

## 安全說明

- 兩個端點都對任何人開放，這是登入所必需。`MapPolhemExternalSignIn` 會回傳 builder，宿主可以用它限制頻率。
- 任何 Google 帳號都能走到連結身分的步驟，但仍需要維運人員的密碼。要限制在單一組織，請在 Google 把應用程式註冊為內部使用。
- `HttpClientFactory` 提供的 client 不得跟隨重新導向。
- 在自己的行程內載入後端、不提供 HTTP 的宿主，沒有讓提供者返回的位址，所以無法使用外部登入。
- 伺服器會向維運人員輸入的提供者位址送出請求；只有已登入的維運人員能設定它。
