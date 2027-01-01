using System.ComponentModel;
using Bunit;
using Bunit.Rendering;
using Polhem.Definition.Identity;

namespace Polhem.Web.Blazor.BehaviorTests
{
    // The identity providers of the deployment, and the identities linked to the operator's own account.
    public abstract partial class OperatorConsoleBehaviorTests
    {
        private const string ProviderDialog = ".polhem-operator-provider-dialog";
        private const string OtherDirectory = "7f3c0000-0000-0000-0000-000000000002";

        private IRenderedComponent<ContainerFragment> RenderProviders()
        {
            var cut = RenderCompanies();
            ShowTab(cut, 3);
            cut.WaitForAssertion(() => Assert.Contains("Contoso Entra", cut.Find(".polhem-operator-table").TextContent, StringComparison.Ordinal));
            return cut;
        }

        private IRenderedComponent<ContainerFragment> RenderAccount()
        {
            var cut = RenderCompanies();
            ShowTab(cut, 4);
            cut.WaitForAssertion(() => Assert.Contains("pat@example.com", cut.Find(".polhem-operator-table").TextContent, StringComparison.Ordinal));
            return cut;
        }

        private static IRenderedComponent<ContainerFragment> Fill(IRenderedComponent<ContainerFragment> cut, string field, string value)
        {
            Input(cut, $"polhem-operator-dialog__{field}").Input(value);
            return cut;
        }

        [Fact]
        [DisplayName("The provider page shows the address to register and each provider's id, kind and status")]
        public void Providers_Lists()
        {
            var cut = RenderProviders();

            Assert.Equal(_backend.CallbackUrl, cut.Find(".polhem-operator__callback-address").TextContent);
            var entra = cut.FindAll(RowSelector)[0].TextContent;
            Assert.Contains("entra", entra, StringComparison.Ordinal);
            Assert.Contains("Microsoft Entra ID", entra, StringComparison.Ordinal);
            Assert.Contains("Enabled", entra, StringComparison.Ordinal);
            Assert.Contains("Disabled", cut.FindAll(RowSelector)[1].TextContent, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A server without external sign-in or without an encryption key says so, and offers no new provider")]
        public void Providers_ServerNotReady_SaysSo()
        {
            _backend.CallbackUrl = string.Empty;
            _backend.CanStoreSecret = false;

            var cut = RenderProviders();

            Assert.NotEmpty(cut.FindAll(".polhem-operator__off"));
            Assert.NotEmpty(cut.FindAll(".polhem-operator__no-key"));
            Assert.Empty(cut.FindAll(".polhem-operator__callback"));
            Assert.True(IsDisabled(cut.Find(".polhem-operator__add-provider")));
        }

        [Fact]
        [DisplayName("A provider is disabled and enabled from its row")]
        public void Providers_Toggle_ChangesStatus()
        {
            var cut = RenderProviders();

            RowButton(cut, "Contoso Entra", "polhem-operator__toggle").Click();

            cut.WaitForAssertion(() => Assert.Equal("Enable", RowButton(cut, "Contoso Entra", "polhem-operator__toggle").TextContent.Trim()));
            Assert.False(_backend.Providers[0].Enabled);
        }

        [Fact]
        [DisplayName("A new Microsoft Entra provider is added from its directory id, and its address is built from it")]
        public void Providers_AddEntra_BuildsAddress()
        {
            var cut = RenderProviders();
            cut.Find(".polhem-operator__add-provider").Click();
            cut.WaitForAssertion(() => cut.Find(ProviderDialog));
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));

            Fill(Fill(Fill(Fill(Fill(cut, "id", "corp"), "name", "Corp"), "directory", $" {OtherDirectory} "), "client", "client-3"), "client-secret", "s3cret");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(ProviderDialog)));
            var saved = Assert.Single(_backend.SavedProviders);
            Assert.True(saved is { IsNew: true, Enabled: true, Kind: IdentityProviderKind.MicrosoftEntra, ClientSecret: "s3cret" });
            Assert.Equal($"https://login.microsoftonline.com/{OtherDirectory}/v2.0", saved.Issuer);
            Assert.Contains("Corp", cut.Find(".polhem-operator-table").TextContent, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("The fields follow the kind: Google has no address, another provider has one, and only Entra asks for a directory")]
        public async Task Providers_Kind_ChangesFields()
        {
            var cut = RenderProviders();
            cut.Find(".polhem-operator__add-provider").Click();
            cut.WaitForAssertion(() => Assert.Contains("Application (client) ID", cut.Find(ProviderDialog).TextContent, StringComparison.Ordinal));

            await ChooseAsync(cut, "polhem-operator-dialog__kind", nameof(IdentityProviderKind.Google));
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-operator-dialog__directory")));
            Assert.Empty(cut.FindAll(".polhem-operator-dialog__address"));
            Assert.DoesNotContain("Application (client) ID", cut.Find(ProviderDialog).TextContent, StringComparison.Ordinal);

            await ChooseAsync(cut, "polhem-operator-dialog__kind", nameof(IdentityProviderKind.OpenIdConnect));
            cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".polhem-operator-dialog__address")));
            Fill(cut, "address", "https://login.example.com");
            cut.Find(".polhem-operator-dialog__test").Click();
            cut.WaitForAssertion(() => Assert.Equal(["https://login.example.com"], _backend.TestedIssuers));
        }

        [Fact]
        [DisplayName("Editing keeps the id, shows no secret, and an empty one is sent as empty")]
        public void Providers_Edit_KeepsSecret()
        {
            var cut = RenderProviders();
            RowButton(cut, "Contoso Entra", "polhem-operator__edit-provider").Click();
            cut.WaitForAssertion(() => cut.Find(ProviderDialog));
            Assert.True(Input(cut, "polhem-operator-dialog__id").HasAttribute("disabled"));
            Assert.Equal("7f3c0000-0000-0000-0000-000000000001", Input(cut, "polhem-operator-dialog__directory").GetAttribute("value"));
            Assert.Equal("Set. Leave empty to keep it.", Input(cut, "polhem-operator-dialog__client-secret").GetAttribute("placeholder"));

            Fill(cut, "name", "Contoso");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(ProviderDialog)));
            var saved = Assert.Single(_backend.SavedProviders);
            Assert.True(saved is { IsNew: false, ProviderName: "Contoso", ClientSecret: "", Issuer: OperatorConsoleTestBackend.EntraIssuer });
            Assert.Equal((OperatorConsoleTestBackend.EntraIssuer, "client-1"), (saved.PreviousIssuer, saved.PreviousClientId));
        }

        [Fact]
        [DisplayName("A change that strands linked identities asks first; cancelling keeps the dialog and its values, and saving anyway confirms")]
        public void Providers_ChangeAddress_AsksFirst()
        {
            var cut = RenderProviders();
            RowButton(cut, "Contoso Entra", "polhem-operator__edit-provider").Click();
            cut.WaitForAssertion(() => cut.Find(ProviderDialog));
            Fill(cut, "directory", OtherDirectory);
            // The stored secret belongs to the old address.
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
            Assert.True(string.IsNullOrEmpty(Input(cut, "polhem-operator-dialog__client-secret").GetAttribute("placeholder")));
            Fill(cut, "client-secret", "n3w");

            Accept(cut);
            cut.WaitForAssertion(() => Assert.Contains("3 operator identities are linked", cut.Find(".polhem-confirm-dialog__message").TextContent, StringComparison.Ordinal));
            cut.Find(".polhem-confirm-dialog__cancel").Click();
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-confirm-dialog__message")));
            Assert.Equal(OtherDirectory, Input(cut, "polhem-operator-dialog__directory").GetAttribute("value"));
            Assert.Equal(OperatorConsoleTestBackend.EntraIssuer, _backend.Providers[0].Issuer);

            Accept(cut);
            cut.WaitForAssertion(() => cut.Find(".polhem-confirm-dialog__confirm"));
            cut.Find(".polhem-confirm-dialog__confirm").Click();

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(ProviderDialog)));
            Assert.Equal([false, false, true], _backend.SavedProviders.Select(s => s.ConfirmIdentityImpact));
        }

        [Fact]
        [DisplayName("The result of a test stands for the address that was tested, and a failure shows what the server found")]
        public void Providers_Test_FollowsAddress()
        {
            _backend.TestFailure = "The address does not answer.";
            var cut = RenderProviders();
            RowButton(cut, "Contoso Entra", "polhem-operator__edit-provider").Click();
            cut.WaitForAssertion(() => cut.Find(ProviderDialog));

            cut.Find(".polhem-operator-dialog__test").Click();
            cut.WaitForAssertion(() => Assert.Contains(_backend.TestFailure, cut.Find(".polhem-operator-dialog__test-result").TextContent, StringComparison.Ordinal));
            Fill(cut, "directory", OtherDirectory);

            Assert.Empty(cut.FindAll(".polhem-operator-dialog__test-result"));
        }

        [Fact]
        [DisplayName("A provider the server refuses keeps the dialog and shows why")]
        public void Providers_Refused_KeepsDialog()
        {
            var cut = RenderProviders();
            cut.Find(".polhem-operator__add-provider").Click();
            cut.WaitForAssertion(() => cut.Find(ProviderDialog));
            Fill(Fill(Fill(Fill(Fill(cut, "id", "taken"), "name", "Corp"), "directory", OtherDirectory), "client", "client-3"), "client-secret", "s3cret");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("The provider exists.", cut.Find($"{ProviderDialog} .polhem-operator__error").TextContent, StringComparison.Ordinal));
        }

        [Fact]
        [DisplayName("The account page has the password form and the linked identities with their times")]
        public void Account_ListsIdentities()
        {
            var cut = RenderAccount();

            Assert.NotEmpty(cut.FindAll("form.polhem-operator-password"));
            var row = Assert.Single(cut.FindAll(RowSelector)).TextContent;
            Assert.Contains("login.microsoftonline.com/7f3c", row, StringComparison.Ordinal);
            Assert.Contains("2027-01-01 10:20", row, StringComparison.Ordinal);
            Assert.Contains("2027-01-01 14:05", row, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("Unlinking an identity takes the current password")]
        public void Account_Unlink_NeedsPassword()
        {
            var cut = RenderAccount();
            cut.Find(".polhem-operator__unlink").Click();
            cut.WaitForAssertion(() => Assert.Contains("pat@example.com can no longer sign in", cut.Find(".polhem-operator-dialog__message").TextContent, StringComparison.Ordinal));
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));

            Fill(cut, "password", "wrong");
            Accept(cut);
            cut.WaitForAssertion(() => Assert.Contains("The current password is wrong.", cut.Find(".polhem-operator-unlink-dialog .polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Single(_backend.Identities);

            Fill(cut, "password", OperatorConsoleTestBackend.CurrentPassword);
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("No external identities", cut.Find(".polhem-operator__empty").TextContent, StringComparison.Ordinal));
            Assert.Empty(_backend.Identities);
        }
    }
}
