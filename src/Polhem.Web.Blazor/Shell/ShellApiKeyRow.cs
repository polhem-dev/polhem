using Polhem.Definition.Security;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// An issued API key as the operator console lists it, with its days in the operator's time zone.
    /// </summary>
    public sealed class ShellApiKeyRow
    {
        internal ShellApiKeyRow(ApiKeySummary key, string timeZone)
        {
            Key = key;
            ExpiryDay = OperatorConsoleRules.ToDay(key.ExpiredAt, timeZone);
            IssuedDay = OperatorConsoleRules.ToDay(key.IssuedAt, timeZone);
        }

        internal ApiKeySummary Key { get; }

        internal DateOnly? ExpiryDay { get; }

        internal DateOnly? IssuedDay { get; }

        internal string TypeText => ShellIssueApiKeyDialogBase.TypeText(Key.KeyType);

        internal string StatusText
            => PolhemShellText.Get(Key.Enabled ? PolhemShellText.OperatorKeyEnabled : PolhemShellText.OperatorKeyDisabled);

        internal string ToggleText
            => PolhemShellText.Get(Key.Enabled ? PolhemShellText.OperatorKeyDisable : PolhemShellText.OperatorKeyEnable);
    }
}
