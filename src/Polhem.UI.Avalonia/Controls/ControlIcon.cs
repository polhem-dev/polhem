using Avalonia.Controls;
using Avalonia.Media;

namespace Polhem.UI.Avalonia.Controls
{
    /// <summary>
    /// The vector icons several controls share.
    /// </summary>
    /// <remarks>
    /// An icon is never written as a character: in a browser the only font is the one the head bundles, and a
    /// character that font lacks is drawn as a box. <c>IconCharacterGateTests</c> checks it.
    /// </remarks>
    internal static class ControlIcon
    {
        // All on a 24 grid.
        internal const string Dismiss =
            "M6.7 5.3a1 1 0 0 0-1.4 1.4L10.6 12l-5.3 5.3a1 1 0 1 0 1.4 1.4l5.3-5.3 5.3 5.3a1 1 0 0 0 1.4-1.4L13.4 12" +
            "l5.3-5.3a1 1 0 0 0-1.4-1.4L12 10.6 6.7 5.3Z";
        internal const string More =
            "M5 10a2 2 0 1 0 0 4a2 2 0 0 0 0-4Zm7 0a2 2 0 1 0 0 4a2 2 0 0 0 0-4Zm7 0a2 2 0 1 0 0 4a2 2 0 0 0 0-4Z";
        internal const string Expanded = "M4 8h16l-8 9Z";
        internal const string Collapsed = "M8 4v16l9-8Z";

        /// <summary>Creates an icon of the given geometry.</summary>
        /// <param name="geometry">The path data, one of the constants of this class.</param>
        /// <param name="size">The width and height.</param>
        internal static PathIcon Create(string geometry, double size = 12)
        {
            var icon = new PathIcon { Width = size, Height = size };
            // `Geometry.Parse` needs platform services that are absent when unit tests build a control without an
            // Avalonia platform, so the path is parsed on first visual attach.
            icon.AttachedToVisualTree += (_, _) => icon.Data ??= Geometry.Parse(geometry);
            return icon;
        }
    }
}
