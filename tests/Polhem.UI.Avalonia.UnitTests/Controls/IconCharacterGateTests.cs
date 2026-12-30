using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using Polhem.Tests.Shared;

namespace Polhem.UI.Avalonia.UnitTests.Controls
{
    /// <summary>
    /// Keeps the text the front end writes itself inside what the bundled Inter font can draw. A browser head has no
    /// other font, so a character Inter lacks is drawn as a box there, while the desktop hides the gap by borrowing the
    /// character from the operating system.
    /// </summary>
    public class IconCharacterGateTests
    {
        // Looked up in the character map of the fonts in Avalonia.Fonts.Inter 12.2.2. Look a new character up there
        // before adding it; one that is missing becomes a vector icon in `ControlIcon`.
        private const string InInter = "–—·●▲▼−↑↓⚠≥≤";

        // The language list names each language in its own script; the browser heads do not offer the switch.
        private const string LanguageList = "ShellLanguage.cs";

        private static readonly Regex s_literal = new(
            "\"(?:\\\\.|[^\"\\\\])*\"", RegexOptions.None, TimeSpan.FromSeconds(1));
        private static readonly Regex s_escape = new(
            @"\\u([0-9A-Fa-f]{4})", RegexOptions.None, TimeSpan.FromSeconds(1));

        [Theory]
        [InlineData("Polhem.UI.Avalonia")]
        [InlineData("Polhem.UI.Avalonia.Shell")]
        [InlineData("Polhem.UI.Core")]
        [DisplayName("No string literal holds a character the bundled font cannot draw")]
        public void Literals_UseOnlyCharactersInTheBundledFont(string project)
        {
            var files = Directory.EnumerateFiles(Path.Combine(RepoRoot.Find(), "src", project), "*.*", SearchOption.AllDirectories)
                .Where(p => p.EndsWith(".cs", StringComparison.Ordinal) || p.EndsWith(".axaml", StringComparison.Ordinal))
                .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                .Where(p => Path.GetFileName(p) != LanguageList)
                .ToList();
            Assert.NotEmpty(files);

            Assert.Empty(files.SelectMany(path => File.ReadLines(path)
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(MissingCharacters)
                .Select(c => $"{Path.GetFileName(path)}: '{c}' (U+{(int)c:X4})")));
        }

        [Theory]
        [InlineData("Content = \"✕\"", true)]
        [InlineData("Content = \"\\u2715\"", true)]
        [InlineData("Content = \"↑\"", false)]
        [InlineData("Content = \"Close\"", false)]
        [DisplayName("The check finds a missing character written directly or as an escape")]
        public void MissingCharacters_Literal_FindsWhatInterLacks(string line, bool expected)
        {
            Assert.Equal(expected, MissingCharacters(line).Any());
        }

        private static IEnumerable<char> MissingCharacters(string line)
            => s_literal.Matches(line)
                .SelectMany(m => s_escape.Replace(m.Value, e => ((char)int.Parse(
                    e.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString()))
                .Where(c => c > '\u00FF' && !InInter.Contains(c, StringComparison.Ordinal));
    }
}
