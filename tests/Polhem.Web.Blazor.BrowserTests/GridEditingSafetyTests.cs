using System.ComponentModel;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Polhem.Web.Blazor.BrowserTests
{
    /// <summary>
    /// A cell opens its editor after a round trip, and a key typed in between must not be lost or land elsewhere. Only a
    /// real browser shows this: replaying a key from script, and whether leaving then fires <c>change</c>, are browser
    /// behavior that bUnit does not run.
    /// </summary>
    public abstract class GridEditingSafetyTests
    {
        private const string Initial = "Bolt|1;Nut|2";
        private const string EditorModule = "polhem-grid-editor.js";

        // Holds the editor back after it rendered, the moment a busy server stretches: the text is gone, so the focus is
        // on the body, and script has not focused the editor yet.
        private const string LateFocus = """

            export async function focusEditor(...args) {
                await new Promise(resolve => setTimeout(resolve, 500));
                return focusEditorNow(...args);
            }
            """;
        private readonly BrowserSiteFixture _fixture;

        /// <summary>
        /// Initializes a new instance of <see cref="GridEditingSafetyTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        protected GridEditingSafetyTests(BrowserSiteFixture fixture) => _fixture = fixture;

        private static ILocator Cell(IPage page, int row, int column)
            => page.Locator("tr.polhem-grid__row").Nth(row).Locator(".polhem-grid-cell__text, .polhem-grid-cell__editor").Nth(column);

        private static Task WaitForDataAsync(IPage page, string expected)
            => Assertions.Expect(page.Locator("#data")).ToHaveTextAsync(expected);

        private async Task<IPage> OpenAsync(bool slow = false, bool lateFocus = false)
        {
            var page = await _fixture.Browser.NewPageAsync().ConfigureAwait(false);
            if (lateFocus)
            {
                await page.RouteAsync(url => url.Contains(EditorModule, StringComparison.Ordinal), async route =>
                {
                    var response = await route.FetchAsync().ConfigureAwait(false);
                    // Renames the module's own function whether or not it is async; a name left in place would clash with
                    // the export added below and stop the module from loading.
                    string script = Regex.Replace(await response.TextAsync().ConfigureAwait(false),
                        @"export (async )?function focusEditor\(", "$1function focusEditorNow(", RegexOptions.None, TimeSpan.FromSeconds(1));
                    await route.FulfillAsync(new RouteFulfillOptions { Response = response, Body = script + LateFocus }).ConfigureAwait(false);
                }).ConfigureAwait(false);
            }
            await page.GotoAsync(slow ? _fixture.SlowAddress : _fixture.Address).ConfigureAwait(false);
            await Assertions.Expect(Cell(page, 0, 0)).ToHaveTextAsync("Bolt").ConfigureAwait(false);
            // The module holding keys loads with the first cell, after the circuit connects.
            await page.WaitForFunctionAsync(
                "performance.getEntriesByType('resource').some(e => e.name.includes('polhem-grid-editor.js'))").ConfigureAwait(false);
            return page;
        }

        [BrowserFact]
        [DisplayName("Text typed before the editor arrives is written when the user tabs away before it arrives")]
        public async Task SlowLink_TypeThenTabBeforeEditor_WritesTheText()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Keyboard.PressAsync("Tab");

            await WaitForDataAsync(page, "Washer|1;Nut|2");
        }

        [BrowserFact]
        [DisplayName("After the tab that waited for the editor, the next cell has the editor and the focus")]
        public async Task SlowLink_TypeThenTabBeforeEditor_MovesToTheNextCell()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Keyboard.PressAsync("Tab");

            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("tr.polhem-grid__row").Nth(0).Locator(".polhem-field-editor--numeric input")).ToHaveCountAsync(1);
        }

        [BrowserFact]
        [DisplayName("Enter writes the typed text, closes the editor and leaves the focus on the cell")]
        public async Task Enter_WritesClosesAndKeepsTheFocus()
        {
            var page = await OpenAsync();

            await Cell(page, 0, 0).FocusAsync();
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToBeFocusedAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Keyboard.PressAsync("Enter");

            await WaitForDataAsync(page, "Washer|1;Nut|2");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(0);
            await Assertions.Expect(Cell(page, 0, 0)).ToBeFocusedAsync();
        }

        [BrowserFact]
        [DisplayName("Enter pressed before the editor arrives writes the text typed before it and closes the editor")]
        public async Task SlowLink_TypeThenEnterBeforeEditor_WritesAndCloses()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Keyboard.PressAsync("Enter");

            await WaitForDataAsync(page, "Washer|1;Nut|2");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(0);
            await Assertions.Expect(Cell(page, 0, 0)).ToBeFocusedAsync();
        }

        [BrowserFact]
        [DisplayName("Text typed after Enter, before the editor arrives, opens the cell again as it does on a fast link")]
        public async Task SlowLink_EnterThenTypeBeforeEditor_ReopensTheCell()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.TypeAsync("7");

            await WaitForDataAsync(page, "5|1;Nut|2");
            var input = page.Locator(".polhem-grid-cell__editor input");
            await Assertions.Expect(input).ToHaveValueAsync("7");
            await Assertions.Expect(input).ToBeFocusedAsync();
            await page.Locator("#capture").ClickAsync();
            await Assertions.Expect(page.Locator("#captured")).ToHaveTextAsync("7|1;Nut|2");
        }

        [BrowserFact]
        [DisplayName("A button clicked after Enter, before the editor arrives, runs after the typed text is written")]
        public async Task SlowLink_EnterThenClickButtonBeforeEditor_RunsTheButton()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Enter");
            await page.Locator("#capture").ClickAsync();

            await Assertions.Expect(page.Locator("#captured")).ToHaveTextAsync("5|1;Nut|2");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(0);
        }

        [BrowserFact]
        [DisplayName("Keys typed after Enter and a click outside the grid go to where the click landed")]
        public async Task SlowLink_EnterThenClickOutsideThenType_SplitsTheText()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Enter");
            await page.Locator("#outside").ClickAsync();
            await page.Keyboard.TypeAsync("note");

            await WaitForDataAsync(page, "5|1;Nut|2");
            await Assertions.Expect(page.Locator("#outside")).ToHaveValueAsync("note");
        }

        [BrowserFact]
        [DisplayName("Text typed between Enter and Tab stays in its cell and does not reach the next one")]
        public async Task SlowLink_EnterThenTypeThenTab_KeepsTextInItsCell()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.TypeAsync("7");
            await page.Keyboard.PressAsync("Tab");

            await WaitForDataAsync(page, "7|1;Nut|2");
            var next = page.Locator(".polhem-field-editor--numeric input");
            await Assertions.Expect(next).ToBeFocusedAsync();
            await Assertions.Expect(next).ToHaveValueAsync("1");
        }

        [BrowserFact]
        [DisplayName("Tab after Enter, before the editor arrives, moves to the next cell with the text typed after it")]
        public async Task SlowLink_EnterThenTabThenType_WritesTheNextCell()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("7");
            await page.Keyboard.PressAsync("Tab");

            await WaitForDataAsync(page, "5|7;Nut|2");
        }

        [BrowserFact]
        [DisplayName("Text typed after a tab out of the last cell is dropped and a button still works")]
        public async Task SlowLink_TabFromLastCellThenType_DropsTheTextAndKeepsButtonsWorking()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 1, 1).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("7");

            await WaitForDataAsync(page, "Bolt|1;Nut|5");
            await page.Locator("#capture").ClickAsync();
            await Assertions.Expect(page.Locator("#captured")).ToHaveTextAsync("Bolt|1;Nut|5");
        }

        [BrowserFact]
        [DisplayName("A button clicked after a tab out of the last cell, before the editor arrives, runs")]
        public async Task SlowLink_TabFromLastCellThenClickButton_RunsTheButton()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 1, 1).FocusAsync();
            await page.Keyboard.TypeAsync("5");
            await page.Keyboard.PressAsync("Tab");
            await page.Locator("#capture").ClickAsync();

            await Assertions.Expect(page.Locator("#captured")).ToHaveTextAsync("Bolt|1;Nut|5");
        }

        [BrowserFact]
        [DisplayName("Enter before a multi-line editor arrives is a new line and a button still works")]
        public async Task SlowLink_EnterInMemoBeforeEditor_AddsANewLine()
        {
            var page = await OpenAsync(slow: true);

            await page.Locator("#memo-layout").ClickAsync();
            await Assertions.Expect(page.Locator(".polhem-grid-cell__text")).ToHaveCountAsync(2);
            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("a");
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.TypeAsync("b");

            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor textarea").First).ToHaveValueAsync("a\nb");
            await page.Locator("#capture").ClickAsync();
            await Assertions.Expect(page.Locator("#captured")).ToContainTextAsync("Nut|2");
        }

        [BrowserFact]
        [DisplayName("Keys held for a drop-down that takes no text are dropped after Enter and a button still works")]
        public async Task SlowLink_EnterThenTypeInDropDownBeforeEditor_KeepsButtonsWorking()
        {
            var page = await OpenDropDownLayoutAsync();

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.TypeAsync("7");

            var input = page.Locator(".polhem-grid-cell__editor input").First;
            await Assertions.Expect(input).ToBeFocusedAsync();
            await page.Locator("#capture").ClickAsync();
            await Assertions.Expect(page.Locator("#captured")).ToHaveTextAsync(Initial);
        }

        [BrowserFact]
        [DisplayName("Tab after Enter in a drop-down moves to the next cell without the keys typed before it")]
        public async Task SlowLink_EnterThenTypeThenTabInDropDown_MovesWithoutTheText()
        {
            var page = await OpenDropDownLayoutAsync();

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.TypeAsync("7");
            await page.Keyboard.PressAsync("Tab");

            var next = page.Locator(".polhem-field-editor--numeric input");
            await Assertions.Expect(next).ToBeFocusedAsync();
            await Assertions.Expect(next).ToHaveValueAsync("1");
            await WaitForDataAsync(page, Initial);
        }

        private async Task<IPage> OpenDropDownLayoutAsync()
        {
            var page = await OpenAsync(slow: true);
            await page.Locator("#drop-down-layout").ClickAsync();
            // Until the new layout arrived the cells still open text editors.
            await Assertions.Expect(page.Locator("th").Filter(new LocatorFilterOptions { HasText = "Choice" })).ToHaveCountAsync(1);
            return page;
        }

        [BrowserFact]
        [DisplayName("Enter on a numeric cell writes the number and closes the editor")]
        public async Task Enter_NumericCell_WritesAndCloses()
        {
            var page = await OpenAsync();

            await Cell(page, 1, 1).FocusAsync();
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToBeFocusedAsync();
            await page.Keyboard.TypeAsync("7");
            await page.Keyboard.PressAsync("Enter");

            await WaitForDataAsync(page, "Bolt|1;Nut|7");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(0);
        }

        [BrowserFact]
        [DisplayName("A click on another cell before the editor arrives does not move the text there")]
        public async Task SlowLink_TypeThenClickOtherCell_KeepsTextInItsCell()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("Washer");
            await Cell(page, 1, 0).ClickAsync();
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToHaveValueAsync("Washer");
            await page.Locator("#outside").FocusAsync();

            await WaitForDataAsync(page, "Washer|1;Nut|2");
        }

        [BrowserFact]
        [DisplayName("Text typed before the editor arrives is written when the user clicks outside the grid before it arrives")]
        public async Task SlowLink_TypeThenClickOutside_WritesTheText()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Locator("#outside").ClickAsync();

            await WaitForDataAsync(page, "Washer|1;Nut|2");
            await Assertions.Expect(page.Locator("#outside")).ToBeFocusedAsync();
        }

        [BrowserFact]
        [DisplayName("A button clicked before the editor arrives runs after the typed text is written")]
        public async Task SlowLink_TypeThenClickButton_RunsAfterTheTextIsWritten()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Locator("#capture").ClickAsync();

            await Assertions.Expect(page.Locator("#captured")).ToHaveTextAsync("Washer|1;Nut|2");
        }

        [BrowserFact]
        [DisplayName("A second click on the same cell before the editor arrives stays in the cell")]
        public async Task SlowLink_TypeThenClickSameCell_StaysInTheEditor()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Keyboard.TypeAsync("Washer");
            await Cell(page, 0, 0).ClickAsync();

            var input = page.Locator(".polhem-grid-cell__editor input");
            await Assertions.Expect(input).ToHaveValueAsync("Washer");
            await Assertions.Expect(input).ToBeFocusedAsync();
            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("A click outside the grid after the editor rendered and before it took the focus still writes the text")]
        public async Task LateFocus_TypeThenClickOutside_WritesTheText()
        {
            var page = await OpenAsync(lateFocus: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Locator(".polhem-grid-cell__editor").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
            await page.Keyboard.TypeAsync("Washer");
            await page.Locator("#outside").ClickAsync();

            await WaitForDataAsync(page, "Washer|1;Nut|2");
            await Assertions.Expect(page.Locator("#outside")).ToBeFocusedAsync();
        }

        [BrowserFact]
        [DisplayName("A click on the same cell after the editor rendered and before it took the focus stays in the cell")]
        public async Task LateFocus_TypeThenClickSameCell_StaysInTheEditor()
        {
            var page = await OpenAsync(lateFocus: true);

            await Cell(page, 0, 0).ClickAsync();
            var editor = page.Locator(".polhem-grid-cell__editor");
            await editor.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
            await page.Keyboard.TypeAsync("Washer");
            await editor.ClickAsync();

            var input = editor.Locator("input");
            await Assertions.Expect(input).ToHaveValueAsync("Washer");
            await Assertions.Expect(input).ToBeFocusedAsync();
            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("Keys typed after a click outside the grid go to where the click landed")]
        public async Task SlowLink_TypeClickOutsideThenType_SplitsTheText()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Locator("#outside").ClickAsync();
            await page.Keyboard.TypeAsync("note");

            await WaitForDataAsync(page, "Washer|1;Nut|2");
            await Assertions.Expect(page.Locator("#outside")).ToHaveValueAsync("note");
        }

        [BrowserFact]
        [DisplayName("Escape after a click outside the grid drops the held keys")]
        public async Task SlowLink_TypeClickOutsideThenEscape_DropsTheKeys()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Locator("#outside").ClickAsync();
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToHaveValueAsync("Bolt");
            await page.Locator("#outside").FocusAsync();

            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("Replayed text is committed when the user leaves the editor after it arrives")]
        public async Task ReplayedText_LeavingTheEditor_Commits()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("Washer");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToHaveValueAsync("Washer");
            await page.Locator("#outside").FocusAsync();

            await WaitForDataAsync(page, "Washer|1;Nut|2");
        }

        [BrowserFact]
        [DisplayName("A number typed before the editor arrives is written as a number")]
        public async Task SlowLink_NumberTyped_WritesTheNumber()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 1).FocusAsync();
            await page.Keyboard.TypeAsync("12.5");
            await page.Keyboard.PressAsync("Tab");

            await WaitForDataAsync(page, "Bolt|12.5;Nut|2");
        }

        [BrowserFact]
        [DisplayName("Escape in an open editor drops what was typed and returns the cell to text with the focus")]
        public async Task Escape_InEditor_DropsTheText()
        {
            var page = await OpenAsync();

            await Cell(page, 0, 0).ClickAsync();
            await page.Locator(".polhem-grid-cell__editor input").WaitForAsync();
            await page.Keyboard.TypeAsync("Washer");
            await page.Keyboard.PressAsync("Escape");

            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(0);
            await Assertions.Expect(Cell(page, 0, 0)).ToBeFocusedAsync();
            await page.Locator("#outside").FocusAsync();
            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("Escape before the editor arrives drops the held keys")]
        public async Task SlowLink_EscapeBeforeEditor_DropsTheKeys()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).FocusAsync();
            await page.Keyboard.TypeAsync("Wa");
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor input")).ToHaveValueAsync("Bolt");
            await page.Locator("#outside").FocusAsync();

            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("Tabbing through the cells keeps one editor open")]
        public async Task Tab_ThroughCells_KeepsOneEditor()
        {
            var page = await OpenAsync();

            await Cell(page, 0, 0).ClickAsync();
            await page.Locator(".polhem-grid-cell__editor input").WaitForAsync();
            foreach (var _ in Enumerable.Range(0, 3))
                await page.Keyboard.PressAsync("Tab");

            await Assertions.Expect(page.Locator("tr.polhem-grid__row").Nth(1).Locator(".polhem-field-editor--numeric input")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(1);
            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("Tabbing faster than the editors arrive still ends on the right cell")]
        public async Task SlowLink_FastTabs_EndOnTheRightCell()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Locator(".polhem-grid-cell__editor input").WaitForAsync();
            foreach (var _ in Enumerable.Range(0, 3))
                await page.Keyboard.PressAsync("Tab");

            await Assertions.Expect(page.Locator("tr.polhem-grid__row").Nth(1).Locator(".polhem-field-editor--numeric input")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(1);
            await WaitForDataAsync(page, Initial);
        }

        [BrowserFact]
        [DisplayName("Text typed after fast tabs lands in the cell the tabs reached")]
        public async Task SlowLink_FastTabsThenType_WritesTheCellReached()
        {
            var page = await OpenAsync(slow: true);

            await Cell(page, 0, 0).ClickAsync();
            await page.Locator(".polhem-grid-cell__editor input").WaitForAsync();
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("Washer");
            await page.Keyboard.PressAsync("Tab");

            await WaitForDataAsync(page, "Bolt|1;Washer|2");
        }

        [BrowserFact]
        [DisplayName("Entering View mode closes the open editor")]
        public async Task ViewMode_ClosesTheEditor()
        {
            var page = await OpenAsync();

            await Cell(page, 0, 0).ClickAsync();
            await page.Locator(".polhem-grid-cell__editor input").WaitForAsync();
            await page.Locator("#mode").ClickAsync();

            await Assertions.Expect(page.Locator(".polhem-grid-cell__editor")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator(".polhem-grid-cell__text")).ToHaveCountAsync(0);
        }
    }
}
