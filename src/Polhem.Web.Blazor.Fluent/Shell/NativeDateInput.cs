namespace Polhem.Web.Blazor.Fluent.Shell
{
    /// <summary>
    /// What the shell's native date inputs share.
    /// </summary>
    internal static class NativeDateInput
    {
        /// <summary>The input type.</summary>
        /// <remarks>
        /// WARNING: keep <c>@bind</c> on these inputs, and give the type through this constant. With a <c>value</c> and an
        /// <c>@onchange</c> instead, the server writes each value back, and over a slow link that overwrites the parts of
        /// the date typed since. With the literal type <c>date</c>, Razor's <c>@bind</c> takes no string. The slow-link
        /// tests of <c>OperatorConsoleTests</c> cover this.
        /// </remarks>
        public const string Type = "date";
    }
}
