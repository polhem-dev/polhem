using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Core.Messages.Form;
using Polhem.Api.Core.Messages.System;
using Polhem.Core.Exceptions;
using Polhem.Core.Serialization;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.UI.Core;
using Polhem.Web.Blazor.Components;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>
    /// Stands in for the backend of the built-in form of the login accounts, with the framework's own definition of it.
    /// </summary>
    public sealed class AccountFormTestBackend
    {
        /// <summary>The account of the signed-in user.</summary>
        public static readonly Guid AdminId = new("aaaaaaaa-0000-0000-0000-000000000011");

        /// <summary>Another account of the company.</summary>
        public static readonly Guid AmyId = new("aaaaaaaa-0000-0000-0000-000000000012");

        /// <summary>The row id the server gives a new account.</summary>
        public static readonly Guid NewId = new("aaaaaaaa-0000-0000-0000-000000000013");

        private readonly FormSchema _schema;

        /// <summary>Initializes a new instance of <see cref="AccountFormTestBackend"/>.</summary>
        public AccountFormTestBackend()
        {
            using var reader = new StreamReader(Defaults.OpenEmbedded("FormSchema/User.FormSchema.xml"));
            _schema = XmlCodec.Deserialize<FormSchema>(reader.ReadToEnd())!;
            Server = new FakeApiServer()
                .On<GetListRequest>($"{SysProgIds.User}.{FormActions.GetList}", _ => new GetListResponse { Table = List() })
                .On<GetDataRequest>($"{SysProgIds.User}.{FormActions.GetData}",
                    request => new GetDataResponse { DataSet = Record(request.RowId, request.RowId == AdminId ? "admin" : "amy", "Amy Chen") })
                .On<GetNewDataRequest>($"{SysProgIds.User}.{FormActions.GetNewData}",
                    _ => new GetNewDataResponse { DataSet = Record(NewId, "bob", "Bob Lin", accept: false) })
                .On<SaveRequest>($"{SysProgIds.User}.{FormActions.Save}", request =>
                {
                    SaveCount++;
                    return new SaveResponse { DataSet = request.DataSet };
                })
                .On<ResetUserPasswordRequest>($"{SysProgIds.User}.{UserActions.ResetUserPassword}", request =>
                {
                    if (ResetFailure is not null) throw new UserMessageException(ResetFailure);
                    Resets.Add((request.RowId, request.NewPassword));
                    return new ResetUserPasswordResponse();
                })
                .On<GetCompanyAccessRequest>($"{SysProgIds.User}.{UserActions.GetCompanyAccess}",
                    _ => new GetCompanyAccessResponse { Companies = Companies })
                .On<SetCompanyAccessRequest>($"{SysProgIds.User}.{UserActions.SetCompanyAccess}", request =>
                {
                    if (AccessFailure is not null) throw new UserMessageException(AccessFailure);
                    AccessChanges.Add((request.RowId, request.AddedCompanyIds, request.RemovedCompanyIds));
                    return new SetCompanyAccessResponse();
                })
                .On<GetGroupAccountsRequest>($"{SysProgIds.User}.{UserActions.GetGroupAccounts}",
                    _ => new GetGroupAccountsResponse { Accounts = GroupAccounts })
                .On<SetGroupAccountEnabledRequest>($"{SysProgIds.User}.{UserActions.SetGroupAccountEnabled}", request =>
                {
                    GroupAccounts.RemoveAll(account => account.RowId == DeletedGrant);
                    if (AccessFailure is not null) throw new UserMessageException(AccessFailure);
                    GroupAccounts.Single(account => account.RowId == request.RowId).Enabled = request.Enabled;
                    return new SetGroupAccountEnabledResponse();
                })
                .On<GetUserQueriesRequest>($"{SysProgIds.User}.{FormActions.GetUserQueries}", _ => new GetUserQueriesResponse())
                .On<GetDefineRequest>($"{SysProgIds.System}.{SystemActions.GetDefine}", request => new GetDefineResponse
                {
                    Xml = request.DefineType switch
                    {
                        DefineType.FormSchema => XmlCodec.Serialize(_schema),
                        DefineType.FormLayout => XmlCodec.Serialize(FormLayoutGenerator.Generate(_schema, SysProgIds.User)),
                        _ => string.Empty,
                    },
                })
                .On<LoginRequest>($"{SysProgIds.System}.{SystemActions.Login}", request => new LoginResponse
                {
                    AccessToken = Guid.NewGuid(),
                    UserId = request.UserId,
                    UserName = request.UserId,
                    Company = new CompanyInfo { CompanyId = request.CompanyId, CompanyName = "Acme", IsHeadCompany = IsHeadCompany },
                    Capabilities = new() { [SysProgIds.User] = Granted },
                    ProgramCapabilities = new() { [SysProgIds.User] = Granted },
                    UserRowId = AdminId,
                });
        }

        /// <summary>Gets the server the client calls.</summary>
        public FakeApiServer Server { get; }

        /// <summary>Gets or sets what the user may do with accounts. It includes Delete, which the form must not offer.</summary>
        public PermissionActions Granted { get; set; }
            = PermissionActions.Read | PermissionActions.Create | PermissionActions.Update | PermissionActions.Delete;

        /// <summary>Gets or sets why the server refuses a new password.</summary>
        public string? ResetFailure { get; set; }

        /// <summary>Gets the passwords that were set, in order.</summary>
        public List<(Guid RowId, string Password)> Resets { get; } = [];

        /// <summary>Gets or sets whether the user signs in to the head company of a group.</summary>
        public bool IsHeadCompany { get; set; }

        /// <summary>Gets the companies of the group: the head company, one the account may enter, one that shut it out, and one without a grant.</summary>
        public List<AccountCompanyAccess> Companies { get; } =
        [
            new() { CompanyId = "hq", CompanyName = "Head Office", IsHeadCompany = true },
            new() { CompanyId = "a", CompanyName = "Subsidiary A", Granted = true, Enabled = true },
            new() { CompanyId = "b", CompanyName = "Subsidiary B", Granted = true },
            new() { CompanyId = "c", CompanyName = "Subsidiary C" },
        ];

        /// <summary>Gets the head company's accounts that were let in: one with roles, and one without a role that was shut out.</summary>
        /// <summary>An account whose grant the head company deletes just before the next change arrives.</summary>
        public Guid DeletedGrant { get; set; }

        public List<GroupAccountSummary> GroupAccounts { get; } =
        [
            new() { RowId = AmyId, UserId = "amy", UserName = "Amy Chen", RoleNames = ["Sales", "Buyer"], AccountEnabled = true, Enabled = true },
            new() { RowId = NewId, UserId = "bob", UserName = "Bob Lin", AccountEnabled = true },
        ];

        /// <summary>Gets or sets why the server refuses a change of a grant.</summary>
        public string? AccessFailure { get; set; }

        /// <summary>Gets the changes of an account's companies, in order.</summary>
        public List<(Guid RowId, string[] Added, string[] Removed)> AccessChanges { get; } = [];

        /// <summary>Gets how many records were saved.</summary>
        public int SaveCount { get; private set; }

        /// <summary>Registers what a form page needs, with its client calling this backend.</summary>
        /// <param name="services">The service collection.</param>
        public void Register(IServiceCollection services)
        {
            services.AddSingleton<IBlazorDefinitionOptions>(new Options());
            services.AddScoped(_ => Server.CreateClient());
            services.AddScoped(sp => new BlazorUserContext(sp.GetRequiredService<Polhem.Api.Client.PolhemApiClient>(), string.Empty));
            services.AddScoped<IUserContext>(sp => sp.GetRequiredService<BlazorUserContext>());
        }

        private DataTable List()
        {
            var table = new DataTable(SysProgIds.User);
            table.Columns.Add(SysFields.RowId, typeof(Guid));
            table.Columns.Add(SysFields.Id, typeof(string));
            table.Columns.Add(SysFields.Name, typeof(string));
            table.Columns.Add("email", typeof(string));
            table.Columns.Add("enabled", typeof(bool));
            table.Rows.Add(AdminId, "admin", "Administrator", string.Empty, true);
            table.Rows.Add(AmyId, "amy", "Amy Chen", string.Empty, true);
            if (SaveCount > 0) table.Rows.Add(NewId, "bob", "Bob Lin", string.Empty, true);
            return table;
        }

        private DataSet Record(Guid rowId, string id, string name, bool accept = true)
        {
            var dataSet = FormValueBinding.BuildEmptyDataSet(_schema);
            var table = dataSet.Tables[SysProgIds.User]!;
            var row = table.NewRow();
            row[SysFields.RowId] = rowId;
            row[SysFields.Id] = id;
            row[SysFields.Name] = name;
            row["enabled"] = true;
            table.Rows.Add(row);
            if (accept) dataSet.AcceptChanges();
            return dataSet;
        }

        private sealed class Options : IBlazorDefinitionOptions
        {
            public string DefaultLanguage => string.Empty;

            public bool UseDefinitionLoader => false;
        }
    }
}
