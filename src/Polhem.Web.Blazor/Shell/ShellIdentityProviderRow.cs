using Polhem.Definition.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// An identity provider as the operator console lists it.
    /// </summary>
    public sealed class ShellIdentityProviderRow
    {
        internal ShellIdentityProviderRow(IdentityProviderSummary provider) { Provider = provider; }

        internal IdentityProviderSummary Provider { get; }

        internal string KindText => PolhemShellText.Get(Provider.Kind);

        internal string StatusText
            => PolhemShellText.Get(Provider.Enabled ? PolhemShellText.OperatorKeyEnabled : PolhemShellText.OperatorKeyDisabled);

        internal string ToggleText
            => PolhemShellText.Get(Provider.Enabled ? PolhemShellText.OperatorKeyDisable : PolhemShellText.OperatorKeyEnable);
    }
}
