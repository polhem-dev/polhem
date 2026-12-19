using System.Data;
using Polhem.Definition.Forms;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.Definition.Sorting;

namespace Polhem.UI.Core.Fields
{
    /// <summary>
    /// The text a grid cell shows for a stored value, the same in every UI head: in the user's culture,
    /// with per-row currency and unit decimals, the composed display fields of a lookup column, and
    /// drop-down codes, Booleans and instants turned into what a person reads.
    /// </summary>
    internal static class GridCellFormatter
    {
        /// <summary>
        /// Formats the text a plain (non-editor) cell of <paramref name="column"/> shows for
        /// <paramref name="row"/>: the composed display fields when the column declares
        /// <see cref="LayoutFieldBase.DisplayFields"/> (a lookup column shows those instead of its raw row id),
        /// otherwise <see cref="FormatCell"/>.
        /// </summary>
        /// <param name="row">The row to read; <c>null</c> gives an empty string.</param>
        /// <param name="column">The layout column being rendered.</param>
        /// <param name="formField">The schema field behind the column, or <c>null</c>.</param>
        /// <param name="currencySettings">The currency master, or <c>null</c> to keep the delivered amount formats.</param>
        /// <param name="defaultCurrencyCode">The currency code used when the row carries none.</param>
        /// <param name="unitSettings">The unit-of-measure master, or <c>null</c> to keep the delivered formats.</param>
        /// <param name="booleanText">Returns the localized text for a Boolean value.</param>
        /// <returns>The cell text.</returns>
        public static string FormatColumnText(DataRow? row, LayoutColumn column, FormField? formField,
            CurrencySettings? currencySettings, string defaultCurrencyCode, UnitSettings? unitSettings,
            Func<bool, string> booleanText)
        {
            ArgumentNullException.ThrowIfNull(column);
            // Only the column's own display fields: a lookup column without them shows its stored value here. The
            // Avalonia grid draws its lookup cells itself and falls back to the schema's display fields there.
            var displayFields = LookupFieldRules.ResolveDisplayFieldNames(column, formField: null);
            return displayFields.Count == 0
                ? FormatCell(row, column, formField, currencySettings, defaultCurrencyCode, unitSettings, booleanText)
                : ComposeDisplayText(row, displayFields, column.DisplayFormat, column.NumberFormat);
        }

        /// <summary>
        /// Formats the value of <paramref name="column"/> on <paramref name="row"/>: a drop-down column shows
        /// its list item's text, or nothing for its column's empty value when no item declares it, an instant
        /// column always shows its time of day, a Boolean outside a check-box column reads as
        /// <paramref name="booleanText"/>, and a number uses the column's delivered format, then
        /// <paramref name="formField"/>'s, or the currency or unit decimals of the row's reference value when the
        /// master is given; this is <see cref="NumericFieldFormat.ResolveFormat"/>, as for an editor.
        /// </summary>
        /// <param name="row">The row to read; <c>null</c> gives an empty string.</param>
        /// <param name="column">The layout column being rendered.</param>
        /// <param name="formField">The schema field behind the column, or <c>null</c>.</param>
        /// <param name="currencySettings">The currency master, or <c>null</c> to keep the delivered amount formats.</param>
        /// <param name="defaultCurrencyCode">The currency code used when the row carries none.</param>
        /// <param name="unitSettings">The unit-of-measure master, or <c>null</c> to keep the delivered formats.</param>
        /// <param name="booleanText">Returns the localized text for a Boolean value.</param>
        /// <returns>The cell text.</returns>
        public static string FormatCell(DataRow? row, LayoutColumn column, FormField? formField,
            CurrencySettings? currencySettings, string defaultCurrencyCode, UnitSettings? unitSettings,
            Func<bool, string> booleanText)
        {
            ArgumentNullException.ThrowIfNull(column);
            ArgumentNullException.ThrowIfNull(booleanText);
            if (row is null || !row.Table.Columns.Contains(column.FieldName)) return string.Empty;
            var raw = row[column.FieldName];

            if (column.ControlType == ControlType.DropDownEdit && formField?.ListItems is { Count: > 0 } items)
            {
                if (FormValueBinding.TryGetListItemText(raw, items, out var itemText))
                    return itemText;
                // A column's empty value that no item declares, such as the zero a new row's numeric column starts at,
                // means nothing was chosen yet, so it shows empty as the drop-down editor does. Any other value no item
                // declares is stored data and still shows, so a code the list lost is not hidden.
                if (IsEmptyValue(raw))
                    return string.Empty;
            }
            if (string.IsNullOrEmpty(column.DisplayFormat))
            {
                if (column.ControlType == ControlType.DateTimeEdit && raw is DateTime instant)
                    return DateTimeFieldFormat.FormatDisplay(instant);
                if (raw is bool flag)
                    return booleanText(flag);
            }

            // A unit-bound column falls back to its delivered format when the row has no unit, so no
            // default unit code is passed here. The schema field supplies the company-baked format a layout
            // column does not carry, the same fallback every numeric editor uses, so a cell and its editor
            // show a value alike.
            string numberFormat = NumericFieldFormat.ResolveFormat(
                column, formField, row, currencySettings, defaultCurrencyCode, unitSettings, string.Empty);
            return FieldValueFormatter.Format(raw, column.DisplayFormat, numberFormat);
        }

        private static bool IsEmptyValue(object raw)
            => raw == DBNull.Value || raw.Equals(FormValueBinding.GetEmptyValue(raw.GetType()));

        /// <summary>
        /// Joins the non-empty values of <paramref name="displayFields"/> on <paramref name="row"/>
        /// (e.g. "D001 - Engineering"), each formatted in the user's culture.
        /// </summary>
        /// <param name="row">The row to read; <c>null</c> gives an empty string.</param>
        /// <param name="displayFields">The field names to show, in order.</param>
        /// <param name="displayFormat">An explicit display format string, or empty.</param>
        /// <param name="numberFormat">The numeric format string, or empty.</param>
        /// <returns>The display text.</returns>
        public static string ComposeDisplayText(DataRow? row, IReadOnlyList<string> displayFields,
            string displayFormat, string numberFormat)
        {
            ArgumentNullException.ThrowIfNull(displayFields);
            if (row is null || displayFields.Count == 0) return string.Empty;
            return LookupDisplay.Compose(displayFields.Select(f => row.Table.Columns.Contains(f)
                ? FieldValueFormatter.Format(row[f], displayFormat, numberFormat)
                : string.Empty));
        }

        /// <summary>
        /// Returns whether a check-box cell is checked: its value reads as <see cref="bool.TrueString"/>, in any case.
        /// </summary>
        /// <param name="row">The row to read, or <c>null</c>.</param>
        /// <param name="fieldName">The check-box field.</param>
        /// <returns><c>true</c> when the row has the field and its value is true.</returns>
        public static bool IsChecked(DataRow? row, string fieldName)
            => row is not null
                && row.Table.Columns.Contains(fieldName)
                && string.Equals(FormValueBinding.ToBindingString(row[fieldName]), bool.TrueString, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the mark a sorted column's caption ends with: a down arrow for a descending sort and an up arrow
        /// otherwise, each after a space.
        /// </summary>
        /// <param name="direction">The column's sort direction, or <c>null</c> when the column is not sorted.</param>
        /// <returns>The mark, or an empty string for an unsorted column.</returns>
        public static string SortMark(SortDirection? direction) => direction switch
        {
            null => string.Empty,
            SortDirection.Desc => " \u25BC",
            _ => " \u25B2",
        };
    }
}
