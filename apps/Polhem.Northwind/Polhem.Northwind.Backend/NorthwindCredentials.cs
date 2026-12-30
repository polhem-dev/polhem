namespace Polhem.Northwind.Backend;

/// <summary>
/// The demo accounts the seeder writes into <c>st_user</c>, and the companies they sign in to: a group of a head
/// company and one subsidiary, which share a database. The login screen the heads share surfaces the credentials so a fresh visitor
/// knows what to type.
/// </summary>
/// <remarks>
/// These are seed values, not a credential check: sign-in runs the framework's own <c>st_user</c>
/// authentication, so the password below is only ever hashed on the way in and compared against
/// the stored hash on the way back.
/// </remarks>
public static class NorthwindCredentials
{
    /// <summary>The demo user id.</summary>
    public const string UserId = "demo";

    /// <summary>The demo password.</summary>
    public const string Password = "demo";

    /// <summary>The display name surfaced through <c>SessionInfo.UserName</c>.</summary>
    public const string DisplayName = "Demo User";

    /// <summary>
    /// The demo user's IANA time zone, seeded into <c>st_user.time_zone</c>. The session takes its
    /// zone from the user's row, which is what every user-facing date is then resolved against.
    /// </summary>
    public const string TimeZone = "Asia/Taipei";

    /// <summary>The demo user's culture, seeded into <c>st_user.culture</c>.</summary>
    public const string Culture = "en-US";

    /// <summary>
    /// The Traditional Chinese demo user id. The account sees the same company and data as
    /// <see cref="UserId"/>; only its culture differs, so signing in with it shows the zh-TW
    /// captions and number and date formats.
    /// </summary>
    public const string ZhTwUserId = "demo-tw";

    /// <summary>The Traditional Chinese demo password.</summary>
    public const string ZhTwPassword = "demo";

    /// <summary>
    /// The Traditional Chinese demo user's display name. It is in English because every account sees it as the creator
    /// of seeded orders, and the browser head has no font for Chinese.
    /// </summary>
    public const string ZhTwDisplayName = "Demo User (zh-TW)";

    /// <summary>The Traditional Chinese demo user's culture, seeded into <c>st_user.culture</c>.</summary>
    public const string ZhTwCulture = "zh-TW";

    /// <summary>
    /// The read-only demo user id. The account holds the <c>OrderViewer</c> role, which may read Order, Category,
    /// Supplier, Customer, Shipper, Department and Employee and nothing else, so it shows a front end hiding the New,
    /// Edit, Save and Delete commands and refusing to open an order line's product, a form it may not read. The other
    /// accounts hold <c>OrderClerk</c>, which may do everything.
    /// </summary>
    public const string ReadOnlyUserId = "demo-ro";

    /// <summary>The read-only demo password.</summary>
    public const string ReadOnlyPassword = "demo";

    /// <summary>The read-only demo user's display name.</summary>
    public const string ReadOnlyDisplayName = "Read-only Demo User";

    /// <summary>
    /// The login id of the account the subsidiary owns. It enters <see cref="SubsidiaryCompanyId"/> only: a grant runs
    /// from the head company to another company, never the other way.
    /// </summary>
    public const string SubsidiaryUserId = "asia";

    /// <summary>The subsidiary account's password.</summary>
    public const string SubsidiaryPassword = "demo";

    /// <summary>The subsidiary account's display name.</summary>
    public const string SubsidiaryDisplayName = "Asia Demo User";

    /// <summary>
    /// The head company of the demo's group, and the company the sign-in screens offer. The seeder names
    /// it in <c>st_tenant.head_company_id</c>. Company-scoped forms (<c>CategoryId="company"</c>) resolve their database
    /// through the company the session signed in to.
    /// </summary>
    public const string CompanyId = "northwind";

    /// <summary>The head company's display name.</summary>
    public const string CompanyName = "Northwind Traders";

    /// <summary>
    /// The subsidiary. It shares the head company's database and keeps its own rows there. <see cref="UserId"/> and
    /// <see cref="ZhTwUserId"/> are granted into it; <see cref="ReadOnlyUserId"/> is not.
    /// </summary>
    public const string SubsidiaryCompanyId = "nwasia";

    /// <summary>The subsidiary's display name.</summary>
    public const string SubsidiaryCompanyName = "Northwind Asia";

    /// <summary>
    /// The tenant customization code the head company maps onto. Becomes the folder name under
    /// <c>PathOptions.CustomizePath</c>, so the customization layer reads
    /// <c>Customize/northwind-demo/Language/{lang}/{namespace}.Language.xml</c>.
    /// </summary>
    /// <remarks>
    /// Companies map many-to-one onto a customization code, so one code with one company is the
    /// smallest arrangement that still exercises the layer. The subsidiary has no code and shows the
    /// packaged definitions. Clearing it — here or on the
    /// <c>CompanyInfo</c> — short-circuits every customization lookup back to the packaged layer.
    /// </remarks>
    public const string CustomizeId = "northwind-demo";

    /// <summary>
    /// The default currency of both demo companies, seeded into <c>st_company.default_currency</c>.
    /// </summary>
    /// <remarks>
    /// A company must carry one. The order form's <c>amount</c> binds no currency field, so its
    /// decimals resolve from this code through <c>Define/CurrencySettings.xml</c>; with the value
    /// empty the framework throws on that resolution instead of guessing.
    /// </remarks>
    public const string DefaultCurrency = "USD";

    /// <summary>
    /// The logical <c>DatabaseSettings</c> id backing both demo companies — the
    /// <c>CompanyInfo.CompanyDatabaseId</c> the router resolves company scope to.
    /// </summary>
    public const string CompanyDatabaseId = "company";

    /// <summary>
    /// Hard-coded Base64 AES-CBC-HMAC combined key (64 bytes) used by the demo when
    /// <c>POLHEM_MASTER_KEY</c> is not set in the environment.
    /// </summary>
    /// <remarks>
    /// Demo-only: a fixed value lets a fresh clone <c>dotnet run</c> with zero setup. It also keeps
    /// sessions alive across a server restart: no API encryption key is configured, so each
    /// session's payload key is derived from this master key and its access token, and a session
    /// restored from <c>st_session</c> after a restart only decrypts if the master key is the same.
    /// This value is public, so anyone can derive those keys. Production hosts inject their own
    /// <c>POLHEM_MASTER_KEY</c> through the deployment mechanism before
    /// <see cref="NorthwindBackend.AddNorthwindBackend"/> runs.
    /// </remarks>
    public const string DemoMasterKey =
        "epzayQV2UPmasMTfmO91cY25/7J35oNUvkNahhYZCl7qEXOdwluR2e41BJ5WIT7c5zVkSFFaDxrXzMiIUe2Dxw==";
}
