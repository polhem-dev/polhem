using System.ComponentModel;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Client;
using Polhem.Web.Blazor.Components;

namespace Polhem.Web.Blazor.BehaviorTests
{
    public abstract partial class ShellBehaviorTests
    {
        private const string ChangePassword = ".polhem-shell__change-password";
        private const string PasswordForm = ".polhem-password-dialog__form";

        /// <summary>Opens the menu under the user's name.</summary>
        /// <param name="cut">The rendered layout.</param>
        protected abstract void OpenUserMenu(IRenderedComponent<ContainerFragment> cut);

        private static void SubmitPasswords(IRenderedComponent<ContainerFragment> cut, string current, string password)
        {
            cut.Find(".polhem-password-dialog__current input").Change(current);
            cut.Find(".polhem-password-dialog__new input").Change(password);
            cut.Find(".polhem-password-dialog__confirm input").Change(password);
            cut.Find(PasswordForm).Submit();
        }

        private void OpenChangePassword(IRenderedComponent<ContainerFragment> cut)
        {
            OpenUserMenu(cut);
            cut.WaitForAssertion(() => cut.Find(ChangePassword));
            cut.Find(ChangePassword).Click();
            cut.WaitForAssertion(() => Assert.Single(cut.FindAll(PasswordForm)));
        }

        [Fact]
        [DisplayName("Change password under the user's name sends both passwords, closes, and stays signed in")]
        public void ChangePassword_FromUserMenu_SendsPasswords()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            OpenChangePassword(cut);

            SubmitPasswords(cut, ShellTestBackend.CurrentPassword, "new-secret");

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(PasswordForm)));
            Assert.Equal("new-secret", Assert.Single(_backend.PasswordChanges));
            Assert.Equal(0, _backend.LogoutCount);
            Assert.NotEmpty(cut.FindAll(".polhem-shell__signout"));
        }

        [Fact]
        [DisplayName("A wrong current password keeps the dialog open with the reason")]
        public void ChangePassword_WrongCurrent_KeepsDialogOpen()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            OpenChangePassword(cut);

            SubmitPasswords(cut, "wrong", "new-secret");

            cut.WaitForAssertion(() => Assert.Contains("current password is incorrect",
                cut.Find(".polhem-password-dialog__error").TextContent, StringComparison.Ordinal));
            Assert.Empty(_backend.PasswordChanges);
        }

        [Fact]
        [DisplayName("On a narrow screen Change password is in the menu, which closes when it is picked")]
        public async Task ChangePassword_Narrow_IsInMenu()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            Assert.Empty(cut.FindAll($".polhem-shell__nav {ChangePassword}"));

            await cut.InvokeAsync(() => cut.FindComponent<CompactViewportObserver>().Instance.CompactChanged.InvokeAsync(true));
            Assert.Empty(cut.FindAll(".polhem-shell__user"));
            cut.Find(".polhem-shell__menu-button").Click();
            cut.Find($".polhem-shell__nav {ChangePassword}").Click();

            cut.WaitForAssertion(() => Assert.Single(cut.FindAll(PasswordForm)));
            Assert.True(IsMenuToggled(cut));
        }

        [Fact]
        [DisplayName("A session that ends while the user menu is open leaves it closed for the next sign-in")]
        public async Task UserMenu_SessionRejected_IsClosedAfterNextSignIn()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            OpenUserMenu(cut);
            cut.WaitForAssertion(() => cut.Find(ChangePassword));
            var client = Services.GetRequiredService<PolhemApiClient>();

            await Task.Run(() => client.OnSessionRejected(client.Session.Credentials));
            cut.WaitForAssertion(() => cut.Find(Company));
            SignInToMenu(cut);

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(ChangePassword)));
        }

        [Fact]
        [DisplayName("An operator's shell has no menu under the name")]
        public void ChangePassword_Operator_HasNoUserMenu()
        {
            var cut = RenderOperatorPage();

            SignInOperator(cut, ShellTestBackend.OperatorId);

            cut.WaitForAssertion(() => cut.Find(".polhem-shell__user"));
            Assert.Empty(cut.FindAll(ChangePassword));
            Assert.Equal("SPAN", cut.Find(".polhem-shell__user").TagName);
        }
    }
}
