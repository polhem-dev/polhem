namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>A value of a list's row with its column's caption, drawn as a cell or as a line of a card.</summary>
    /// <param name="Caption">The caption.</param>
    /// <param name="Value">The value.</param>
    internal sealed record LabeledValue(string Caption, string Value);
}
