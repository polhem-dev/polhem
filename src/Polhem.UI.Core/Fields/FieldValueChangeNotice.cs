using System.Data;
using Polhem.Definition.Forms;

namespace Polhem.UI.Core.Fields
{
    /// <summary>
    /// Remembers which server callback put the message a form view shows, so the view can take it down when the same
    /// field of the same row answers again without one. Every UI head's form view uses this one rule.
    /// </summary>
    /// <remarks>
    /// The view keeps one message line for several sources (the required-field check, a failed save, a callback). A
    /// clean answer takes the message down only while that line still shows the text this callback put there, so a
    /// message another source showed since stays.
    /// </remarks>
    internal sealed class FieldValueChangeNotice
    {
        private DataRow? _row;
        private string _tableName = string.Empty;
        private string _fieldName = string.Empty;
        private string? _message;

        /// <summary>
        /// Formats the messages of an answer that has some, and remembers the field they came from.
        /// </summary>
        /// <param name="e">The answer, which must have messages.</param>
        /// <param name="table">The form table of the answer's table, for the captions, or <c>null</c>.</param>
        /// <returns>The text to show.</returns>
        public string Remember(FieldValueChangeAppliedEventArgs e, FormTable? table)
        {
            ArgumentNullException.ThrowIfNull(e);
            _row = e.Row;
            _tableName = e.TableName;
            _fieldName = e.FieldName;
            _message = e.FormatMessages(table);
            return _message;
        }

        /// <summary>
        /// Returns whether a clean answer takes down the message on screen: the answer has no messages, it is for the
        /// field and row whose earlier answer put the message there, and the view still shows that message.
        /// </summary>
        /// <param name="e">The answer.</param>
        /// <param name="shown">The message the view shows now, or <c>null</c> when it shows none.</param>
        /// <returns>Whether the view clears its message.</returns>
        public bool TakesDown(FieldValueChangeAppliedEventArgs e, string? shown)
        {
            ArgumentNullException.ThrowIfNull(e);
            if (e.HasMessages || _message is null) return false;
            // Table and field names are identifiers, as the schema compares them.
            bool sameField = ReferenceEquals(_row, e.Row)
                && string.Equals(_tableName, e.TableName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(_fieldName, e.FieldName, StringComparison.OrdinalIgnoreCase);
            if (!sameField) return false;
            bool stillShown = string.Equals(shown, _message, StringComparison.Ordinal);
            _row = null;
            _message = null;
            return stillShown;
        }
    }
}
