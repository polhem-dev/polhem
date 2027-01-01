using System.ComponentModel;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Core.Exceptions;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition;
using Polhem.Web.Blazor.Identity;
using Polhem.Web.Blazor.Shell;

namespace Polhem.Web.Blazor.BehaviorTests
{
    // An operator who signs in with an external identity: the buttons, the way back, and the link to an account.
    public abstract partial class ShellBehaviorTests
    {
        private const string ProviderButton = ".polhem-shell-signin__provider";
        private const string ExternalError = ".polhem-shell-signin__external-error";
        private const string LinkForm = "form.polhem-shell-signin__link";

        private readonly FakeExternalSignInStore _store = new();

        private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

        private IRenderedComponent<ContainerFragment> RenderExternalSignIn(string query = "", bool started = true)
        {
            Services.AddSingleton<IShellExternalSignInStore>(_store);
            if (query.Length > 0 && started) { _store.SignIn = new ShellExternalSignIn("entra", "Contoso Entra", "the-verifier"); }
            _backend.Register(Services);
            Navigation.NavigateTo(PolhemShellOperatorHome.Route.TrimStart('/') + query);
            return Render(builder =>
            {
                builder.OpenComponent(0, LayoutType);
                builder.AddAttribute(1, "Body", (RenderFragment)(b => b.AddContent(0, "the operator page")));
                builder.CloseComponent();
            });
        }

        [Fact]
        [DisplayName("The operator page offers each provider under the password form, and a click leaves with a hash of the kept secret")]
        public void ExternalSignIn_Start_KeepsVerifierAndLeaves()
        {
            var cut = RenderExternalSignIn();
            cut.WaitForAssertion(() => Assert.Equal(["Sign in with Contoso Entra", "Sign in with Google"],
                cut.FindAll(ProviderButton).Select(b => b.TextContent.Trim())));
            Assert.NotEmpty(cut.FindAll(Password));

            // bUnit moves the base address along with an external navigation.
            string returnUrl = Navigation.BaseUri + "operator/sign-in";
            cut.FindAll(ProviderButton)[0].Click();

            var signIn = _store.SignIn!;
            // A second click must not replace the verifier while the browser leaves.
            cut.WaitForAssertion(() => Assert.All(cut.FindAll(ProviderButton), b => Assert.True(b.HasAttribute("disabled"))));
            Assert.Equal("entra", signIn.ProviderId);
            Assert.StartsWith(_backend.StartUrl + "?provider=entra&return_url=" + Uri.EscapeDataString(returnUrl) + "&code_challenge=",
                Navigation.Uri, StringComparison.Ordinal);
            Assert.DoesNotContain(signIn.Verifier, Navigation.Uri, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A server without external sign-in, or one that does not know it, leaves the operator page as it was")]
        public void ExternalSignIn_NotOffered_ShowsPasswordOnly()
        {
            _backend.Server.On<ListSignInProvidersRequest>($"{SysProgIds.System}.{SystemActions.ListSignInProviders}",
                _ => throw new UserMessageException("Unknown method."));
            var cut = RenderExternalSignIn();

            cut.WaitForAssertion(() => Assert.NotEmpty(_backend.Server.Calls));

            Assert.Empty(cut.FindAll(ProviderButton));
            Assert.Empty(cut.FindAll(ExternalError));
            SignInOperator(cut, ShellTestBackend.OperatorId);
            cut.WaitForAssertion(() => cut.Find(".polhem-shell__user"));
        }

        [Fact]
        [DisplayName("Coming back with the code of a linked identity opens the console and takes the code out of the address")]
        public void ExternalSignIn_LinkedIdentity_SignsIn()
        {
            var cut = RenderExternalSignIn("?code=" + ShellTestBackend.LinkedCode);

            cut.WaitForAssertion(() => Assert.Equal("Ops (operator)", cut.Find(".polhem-shell__user").TextContent.Trim()));
            Assert.Equal([("entra", ShellTestBackend.LinkedCode, "the-verifier")], _backend.ExternalLogins);
            Assert.True(Services.GetRequiredService<BlazorUserContext>().IsOperator);
            Assert.EndsWith(PolhemShellOperatorHome.Route, Navigation.Uri, StringComparison.Ordinal);
            Assert.Null(_store.SignIn);
        }

        [Fact]
        [DisplayName("While the code is being exchanged the page says so and offers no input")]
        public void ExternalSignIn_Completing_ShowsProgress()
        {
            var answer = new TaskCompletionSource();
            _backend.Server.Hold($"{SysProgIds.System}.{SystemActions.OperatorExternalLogin}", answer.Task);

            var cut = RenderExternalSignIn("?code=" + ShellTestBackend.LinkedCode);

            Assert.Contains("Completing the sign-in", cut.Find(".polhem-shell-signin__completing").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("input"));
            Assert.Empty(cut.FindAll(".polhem-shell-signin__language"));
            answer.SetResult();
            cut.WaitForAssertion(() => cut.Find(".polhem-shell__user"));
        }

        [Theory]
        [InlineData("?error=access_denied", true, 0)]
        [InlineData("?code=expired", true, 1)]
        [InlineData("?code=linked-code", false, 0)]
        [InlineData("?code=linked-code&error=access_denied", true, 0)]
        [DisplayName("A sign-in that failed, a refused code, and a code this tab did not ask for show one message above the form")]
        public void ExternalSignIn_Refused_ReturnsToSignIn(string query, bool started, int sent)
        {
            var cut = RenderExternalSignIn(query, started);

            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(ProviderButton).Count));
            Assert.Equal("The external sign-in was not accepted.", cut.Find(ExternalError).TextContent.Trim());
            Assert.Equal(sent, _backend.ExternalLogins.Count);
            Assert.NotEmpty(cut.FindAll(Password));
            Assert.False(Services.GetRequiredService<BlazorUserContext>().IsOperator);
            Assert.EndsWith(PolhemShellOperatorHome.Route, Navigation.Uri, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A refusal is shown before the providers have been read")]
        public void ExternalSignIn_RefusedOnSlowServer_ShowsFormFirst()
        {
            var answer = new TaskCompletionSource();
            _backend.Server.Hold($"{SysProgIds.System}.{SystemActions.ListSignInProviders}", answer.Task);

            var cut = RenderExternalSignIn("?error=access_denied");

            cut.WaitForAssertion(() => cut.Find(ExternalError));
            Assert.NotEmpty(cut.FindAll(Password));
            Assert.Empty(cut.FindAll(ProviderButton));
            answer.SetResult();
            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(ProviderButton).Count));
        }

        [Fact]
        [DisplayName("An identity linked to no operator asks for the account once, keeps the page after a wrong password, and then signs in")]
        public void ExternalSignIn_NewIdentity_LinksAccount()
        {
            var cut = RenderExternalSignIn("?code=" + ShellTestBackend.NewIdentityCode);
            cut.WaitForAssertion(() => Assert.Contains("Verified by Contoso Entra: pat@example.com",
                cut.Find(".polhem-shell-signin__verified").TextContent, StringComparison.Ordinal));
            Assert.Empty(cut.FindAll(ProviderButton));
            Assert.Empty(cut.FindAll(".polhem-shell-signin__language"));

            Link(cut, "wrong");
            cut.WaitForAssertion(() => Assert.Contains("Invalid username or password.", cut.Find(ExternalError).TextContent, StringComparison.Ordinal));

            Link(cut, ShellTestBackend.CurrentPassword);
            cut.WaitForAssertion(() => cut.Find(".polhem-shell__user"));
            // The spaces around the id are not sent.
            Assert.Equal((ShellTestBackend.LinkTicket, "the-verifier", ShellTestBackend.OperatorId), _backend.Links[^1]);
            Assert.True(Services.GetRequiredService<BlazorUserContext>().IsOperator);
        }

        [Fact]
        [DisplayName("Cancelling the link returns to the sign-in form and links nothing")]
        public void ExternalSignIn_CancelLink_ReturnsToSignIn()
        {
            var cut = RenderExternalSignIn("?code=" + ShellTestBackend.NewIdentityCode);
            cut.WaitForAssertion(() => cut.Find(LinkForm));

            cut.Find(".polhem-shell-signin__cancel-link").Click();

            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(ProviderButton).Count));
            Assert.Empty(cut.FindAll(LinkForm));
            Assert.Empty(_backend.Links);
        }

        [Fact]
        [DisplayName("A host that cannot keep the sign-in ignores a returned code")]
        public void ExternalSignIn_NoStore_IgnoresCode()
        {
            _backend.Register(Services);
            Navigation.NavigateTo(PolhemShellOperatorHome.Route.TrimStart('/') + "?code=" + ShellTestBackend.LinkedCode);

            var cut = Render(builder =>
            {
                builder.OpenComponent(0, LayoutType);
                builder.CloseComponent();
            });

            Assert.NotEmpty(cut.FindAll(Password));
            Assert.Empty(_backend.Server.Calls);
        }

        private static void Link(IRenderedComponent<ContainerFragment> cut, string password)
        {
            cut.Find($"{LinkForm} input:not([type=password])").Change($" {ShellTestBackend.OperatorId} ");
            cut.Find($"{LinkForm} input[type=password]").Change(password);
            cut.Find(LinkForm).Submit();
        }
    }
}
