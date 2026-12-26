using System.ComponentModel;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Definition;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;
using Polhem.Web.Blazor.Components;
using Polhem.Web.Blazor.Controls.Editors;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>
    /// What every UI package's form page must do on the form of the login accounts. A UI package derives from this class
    /// and supplies where its dialogs render.
    /// </summary>
    public abstract partial class AccountFormBehaviorTests : BunitContext, IAsyncLifetime
    {
        private const string Reset = ".polhem-form-page__reset-password";
        private const string Dialog = ".polhem-password-dialog__form";
        private const string Row = "tr.polhem-grid__row";
        private readonly CultureScope _culture = new("en-US");

        /// <inheritdoc />
        Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

        /// <inheritdoc />
        async Task IAsyncLifetime.DisposeAsync()
        {
            _culture.Dispose();
            await DisposeAsync().ConfigureAwait(true);
        }

        /// <summary>Gets the backend of the page.</summary>
        protected AccountFormTestBackend Backend { get; } = new();

        /// <summary>Gets the form page component.</summary>
        protected abstract Type PageType { get; }

        /// <summary>Runs after the backend's services are registered, the first point a test may resolve a service.</summary>
        protected virtual void OnServicesRegistered()
        {
        }

        /// <summary>Finds elements in the open dialogs.</summary>
        /// <param name="cut">The rendered page.</param>
        /// <param name="selector">The selector.</param>
        protected abstract IReadOnlyList<IElement> FindInDialogs(IRenderedComponent<ContainerFragment> cut, string selector);

        private async Task<IRenderedComponent<ContainerFragment>> RenderListAsync()
        {
            Backend.Register(Services);
            OnServicesRegistered();
            var login = await Services.GetRequiredService<Polhem.Api.Client.PolhemApiClient>().System.LoginAsync("ACME", "admin", "secret");
            Services.GetRequiredService<BlazorUserContext>().ApplyLoginResult(login);
            var cut = Render(builder =>
            {
                builder.OpenComponent(0, PageType);
                builder.AddAttribute(1, "ProgId", SysProgIds.User);
                builder.AddAttribute(2, "IsCompact", (bool?)false);
                builder.CloseComponent();
            });
            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(Row).Count));
            return cut;
        }

        private static IElement? Command(IRenderedComponent<ContainerFragment> cut, string key)
            => cut.FindAll(".polhem-form-page__toolbar button, .polhem-form-page__toolbar fluent-button")
                .FirstOrDefault(b => b.TextContent.Trim() == PolhemUIText.Get(PolhemBlazorText.GetLocalizer(null), key));

        private void EnterPasswords(IRenderedComponent<ContainerFragment> cut, string password, string confirmation)
        {
            FindInDialogs(cut, ".polhem-password-dialog__new input")[0].Change(password);
            FindInDialogs(cut, ".polhem-password-dialog__confirm input")[0].Change(confirmation);
            FindInDialogs(cut, Dialog)[0].Submit();
        }

        private void OpenResetFor(IRenderedComponent<ContainerFragment> cut, int row)
        {
            cut.FindAll(Row)[row].Click();
            cut.Find(Reset).Click();
            cut.WaitForAssertion(() => Assert.Single(FindInDialogs(cut, Dialog)));
        }

        [Fact]
        [DisplayName("The account list offers Reset password once an account is selected, and never Delete")]
        public async Task List_OffersResetWithoutDelete()
        {
            var cut = await RenderListAsync();

            Assert.True(cut.Find(Reset).HasAttribute("disabled"));
            Assert.Null(Command(cut, PolhemUIText.Delete));
            cut.FindAll(Row)[1].Click();
            Assert.False(cut.Find(Reset).HasAttribute("disabled"));
        }

        [Fact]
        [DisplayName("A user who may only read accounts has no Reset password")]
        public async Task List_WithoutUpdate_HidesReset()
        {
            Backend.Granted = PermissionActions.Read;

            var cut = await RenderListAsync();

            Assert.Empty(cut.FindAll(Reset));
        }

        [Fact]
        [DisplayName("Resetting names the selected account, sends its new password and closes the dialog")]
        public async Task Reset_SendsPasswordOfSelectedAccount()
        {
            var cut = await RenderListAsync();
            OpenResetFor(cut, 1);

            Assert.Equal("amy Amy Chen", FindInDialogs(cut, ".polhem-password-dialog__account")[0].TextContent.Trim());
            Assert.Empty(FindInDialogs(cut, ".polhem-password-dialog__current"));
            EnterPasswords(cut, "new-secret", "new-secret");

            cut.WaitForAssertion(() => Assert.Empty(FindInDialogs(cut, Dialog)));
            Assert.Equal((AccountFormTestBackend.AmyId, "new-secret"), Assert.Single(Backend.Resets));
        }

        [Fact]
        [DisplayName("Passwords that differ are reported without asking the server")]
        public async Task Reset_Mismatch_ShowsError()
        {
            var cut = await RenderListAsync();
            OpenResetFor(cut, 1);

            EnterPasswords(cut, "new-secret", "other");

            cut.WaitForAssertion(() => Assert.Contains("do not match",
                FindInDialogs(cut, ".polhem-password-dialog__error")[0].TextContent, StringComparison.Ordinal));
            Assert.Empty(Backend.Resets);
        }

        [Fact]
        [DisplayName("A password the server refuses keeps the dialog open with the reason")]
        public async Task Reset_Refused_KeepsDialogOpen()
        {
            Backend.ResetFailure = "The password is too short.";
            var cut = await RenderListAsync();
            OpenResetFor(cut, 1);

            EnterPasswords(cut, "x", "x");

            cut.WaitForAssertion(() => Assert.Contains("too short",
                FindInDialogs(cut, ".polhem-password-dialog__error")[0].TextContent, StringComparison.Ordinal));
            Assert.Single(FindInDialogs(cut, Dialog));
        }

        [Fact]
        [DisplayName("Saving a new account opens the dialog for it, and cancelling keeps the account")]
        public async Task SaveNew_OpensReset_CancelKeepsAccount()
        {
            var cut = await RenderListAsync();
            Command(cut, PolhemUIText.New)!.Click();
            cut.WaitForAssertion(() => Assert.NotNull(Command(cut, PolhemUIText.Save)));

            Command(cut, PolhemUIText.Save)!.Click();

            cut.WaitForAssertion(() => Assert.Single(FindInDialogs(cut, Dialog)));
            Assert.Equal("bob Bob Lin", FindInDialogs(cut, ".polhem-password-dialog__account")[0].TextContent.Trim());
            FindInDialogs(cut, ".polhem-password-dialog__cancel")[0].Click();
            cut.WaitForAssertion(() => Assert.Empty(FindInDialogs(cut, Dialog)));
            cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(Row).Count));
            Assert.Equal(1, Backend.SaveCount);
            Assert.Empty(Backend.Resets);
        }

        [Fact]
        [DisplayName("Saving a new account without the permission to update opens no dialog")]
        public async Task SaveNew_WithoutUpdate_OpensNothing()
        {
            Backend.Granted = PermissionActions.Read | PermissionActions.Create;
            var cut = await RenderListAsync();
            Command(cut, PolhemUIText.New)!.Click();
            cut.WaitForAssertion(() => Assert.NotNull(Command(cut, PolhemUIText.Save)));

            Command(cut, PolhemUIText.Save)!.Click();

            cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(Row).Count));
            Assert.Empty(FindInDialogs(cut, Dialog));
        }

        [Fact]
        [DisplayName("Saving a changed account opens no dialog")]
        public async Task SaveEdited_OpensNothing()
        {
            var cut = await RenderListAsync();
            cut.FindAll(Row)[1].Click();
            Command(cut, PolhemUIText.Edit)!.Click();
            cut.WaitForAssertion(() => Assert.NotNull(Command(cut, PolhemUIText.Save)));

            Command(cut, PolhemUIText.Save)!.Click();

            cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(Row).Count));
            Assert.Empty(FindInDialogs(cut, Dialog));
        }

        [Fact]
        [DisplayName("The user's own account locks Enabled, and another account opened after it does not")]
        public async Task Edit_OwnAccount_LocksEnabled()
        {
            var cut = await RenderListAsync();

            Assert.True(IsEnabledLocked(cut, 0));
            Command(cut, PolhemUIText.Cancel)!.Click();
            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(Row).Count));

            Assert.False(IsEnabledLocked(cut, 1));
        }

        private static bool IsEnabledLocked(IRenderedComponent<ContainerFragment> cut, int row)
        {
            cut.FindAll(Row)[row].Click();
            Command(cut, PolhemUIText.Edit)!.Click();
            cut.WaitForAssertion(() => Assert.NotNull(Command(cut, PolhemUIText.Save)));
            // Each framework draws a locked check box its own way, so the test reads what the editor was given.
            return cut.FindComponent<CheckEditorBase>().Instance.LayoutField!.ReadOnly;
        }
    }
}
