namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>A choice of a combo box in the operator console.</summary>
    /// <param name="Value">The value; empty stands for no filter.</param>
    /// <param name="Text">What the box shows.</param>
    internal sealed record OperatorChoice(string Value, string Text)
    {
        /// <summary>Returns the choices of a combo box.</summary>
        /// <param name="choices">The value and the text of each choice.</param>
        /// <returns>The choices.</returns>
        public static IReadOnlyList<OperatorChoice> From(IEnumerable<KeyValuePair<string, string>> choices)
            => [.. choices.Select(choice => new OperatorChoice(choice.Key, choice.Value))];

        /// <inheritdoc/>
        public override string ToString() => Text;
    }
}
