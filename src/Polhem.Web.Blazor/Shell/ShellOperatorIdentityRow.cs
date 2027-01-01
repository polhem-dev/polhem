using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// An external identity linked to the operator's account, with its times in the operator's time zone.
    /// </summary>
    public sealed class ShellOperatorIdentityRow
    {
        internal ShellOperatorIdentityRow(OperatorIdentitySummary identity, string timeZone)
        {
            Identity = identity;
            LinkedText = OperatorConsoleRules.FormatMinute(identity.LinkedAt, timeZone);
            LastLoginText = OperatorConsoleRules.FormatMinute(identity.LastLoginAt, timeZone);
        }

        internal OperatorIdentitySummary Identity { get; }

        internal string LinkedText { get; }

        internal string LastLoginText { get; }

        internal string IssuerText => Identity.Issuer.StartsWith("https://", StringComparison.Ordinal)
            ? Identity.Issuer["https://".Length..]
            : Identity.Issuer;
    }
}
