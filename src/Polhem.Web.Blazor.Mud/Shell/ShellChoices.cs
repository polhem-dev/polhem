namespace Polhem.Web.Blazor.Mud.Shell
{
    /// <summary>What a MudBlazor select of the operator console shows for its value.</summary>
    internal static class ShellChoices
    {
        /// <summary>Returns the text of a choice.</summary>
        /// <param name="choices">The choices.</param>
        /// <param name="value">The value of the choice.</param>
        /// <returns>The text, empty when no choice has the value.</returns>
        internal static string Text(IReadOnlyList<KeyValuePair<string, string>> choices, string? value)
            => choices.FirstOrDefault(c => string.Equals(c.Key, value ?? string.Empty, StringComparison.Ordinal)).Value ?? string.Empty;
    }
}
