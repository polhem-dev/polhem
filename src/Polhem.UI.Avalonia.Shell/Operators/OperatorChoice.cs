namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>A choice of a combo box in the operator console.</summary>
    /// <param name="Value">The value; empty stands for no filter.</param>
    /// <param name="Text">What the box shows.</param>
    internal sealed record OperatorChoice(string Value, string Text)
    {
        /// <inheritdoc/>
        public override string ToString() => Text;
    }
}
