using Polhem.Definition.Security;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>An issued API key as the operator console lists it.</summary>
    internal sealed class ApiKeyRow
    {
        /// <summary>Initializes the row.</summary>
        /// <param name="key">The key.</param>
        /// <param name="timeZone">The operator's time zone; empty means UTC.</param>
        public ApiKeyRow(ApiKeySummary key, string timeZone)
        {
            var text = ShellLocalizer.Current;
            Key = key;
            ExpiryDay = OperatorConsoleRules.ToDay(key.ExpiredAt, timeZone);
            ToggleText = text[key.Enabled ? "Operator_KeyDisable" : "Operator_KeyEnable"];
            Cells =
            [
                new(text["Operator_KeyId"], key.SysId),
                new(text["Operator_KeyName"], key.SysName),
                new(text["Operator_KeyType"], TypeText(key.KeyType)),
                new(text["Operator_KeyContact"], key.Contact),
                new(text["Operator_KeyStatus"], text[key.Enabled ? "Operator_KeyEnabled" : "Operator_KeyDisabled"]),
                new(text["Operator_KeyExpires"], DayText(ExpiryDay)),
                new(text["Operator_KeyIssued"], DayText(OperatorConsoleRules.ToDay(key.IssuedAt, timeZone))),
            ];
        }

        /// <summary>Gets the key.</summary>
        public ApiKeySummary Key { get; }

        /// <summary>Gets the last day the key is valid, or <c>null</c>.</summary>
        public DateOnly? ExpiryDay { get; }

        /// <summary>Gets the values shown.</summary>
        public IReadOnlyList<LabeledValue> Cells { get; }

        /// <summary>Gets the caption of the button that enables or disables the key.</summary>
        public string ToggleText { get; }

        /// <summary>Returns the text of a key type.</summary>
        /// <param name="type">The type.</param>
        public static string TypeText(ApiKeyType type) => type switch
        {
            ApiKeyType.Internal => ShellLocalizer.Current["Operator_KeyTypeInternal"],
            ApiKeyType.ThirdParty => ShellLocalizer.Current["Operator_KeyTypeThirdParty"],
            _ => type.ToString(),
        };

        private static string DayText(DateOnly? day) => day is null ? "—" : OperatorConsoleRules.FormatDay(day);
    }
}
