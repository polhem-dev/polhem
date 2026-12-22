using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Core.Fields;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>
    /// An audit record as the operator console lists it. A sign-in opens its source and the reason it was refused; an
    /// anomaly opens the complete error, the SQL template and the threshold.
    /// </summary>
    internal sealed partial class AuditLogRow : ObservableObject
    {
        /// <summary>Initializes the row.</summary>
        /// <param name="view">The log.</param>
        /// <param name="entry">The record.</param>
        public AuditLogRow(AuditLogView view, AuditLogEntry entry)
        {
            Cells = [.. BuildCells(view, entry)];
            Details = [.. BuildDetails(view, entry).Where(d => d.Value.Length > 0)];
        }

        /// <summary>Gets the values shown.</summary>
        public IReadOnlyList<LabeledValue> Cells { get; }

        /// <summary>Gets the values shown once the record is opened.</summary>
        public IReadOnlyList<LabeledValue> Details { get; }

        /// <summary>Gets whether the record can be opened.</summary>
        public bool HasDetails => Details.Count > 0;

        /// <summary>Gets whether the record is open.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Marker))]
        public partial bool IsOpen { get; private set; }

        /// <summary>Gets the sign in front of a record that can be opened.</summary>
        public string Marker => IsOpen ? "−" : "+";

        [RelayCommand]
        private void Toggle() => IsOpen = HasDetails && !IsOpen;

        private static IEnumerable<LabeledValue> BuildCells(AuditLogView view, AuditLogEntry entry)
        {
            var text = ShellLocalizer.Current;
            yield return new(text["Operator_Time"], entry.Time is { } time ? DateTimeFieldFormat.FormatDisplay(time) : string.Empty);
            if (view != AuditLogView.DatabaseAnomaly)
            {
                yield return new(text["Operator_Company"], entry.Company);
                yield return new(text["Operator_UserId"], entry.UserId);
            }
            if (view == AuditLogView.SignIn)
            {
                yield return new(text["Operator_UserName"], entry.UserName);
                yield return new(text["Operator_Event"], entry.Event is { } value ? text[$"Operator_Event_{value}"] : string.Empty);
                yield break;
            }
            yield return new(text[view == AuditLogView.ApiAnomaly ? "Operator_Method" : "Operator_Database"], entry.Source);
            yield return new(text["Operator_Kind"], text[$"Operator_Kind_{entry.Kind}"]);
            yield return new(text["Operator_Elapsed"], entry.ElapsedMs);
        }

        private static IEnumerable<LabeledValue> BuildDetails(AuditLogView view, AuditLogEntry entry)
        {
            var text = ShellLocalizer.Current;
            if (view == AuditLogView.SignIn)
            {
                return
                [
                    new(text["Operator_Source"], entry.RecordedBy),
                    new(text["Operator_Reason"], entry.FailReason),
                ];
            }
            return
            [
                new(text["Operator_ErrorType"], entry.ErrorType),
                new(text["Operator_ErrorMessage"], entry.ErrorMessage),
                new(text["Operator_Command"], entry.Command),
                new(text["Operator_Threshold"], entry.ThresholdMs),
                new(text["Operator_AffectedRows"], entry.AffectedRows),
                new(text["Operator_ResultRows"], entry.ResultRows),
            ];
        }
    }
}
