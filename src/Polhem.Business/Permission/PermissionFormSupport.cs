using System.Data;
using System.Data.Common;
using System.Globalization;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Microsoft.Extensions.Logging;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// What <see cref="PermissionModelBusinessObject"/> and <see cref="RoleBusinessObject"/> share: reading a
    /// form's live detail rows, copying the master's id onto them, completing a partial payload from the stored
    /// record, and dropping the company's permission snapshot after a change.
    /// </summary>
    internal static class PermissionFormSupport
    {
        /// <summary>Gets the rows of a table that the save keeps: neither deleted nor detached.</summary>
        internal static IEnumerable<DataRow> LiveRows(DataSet dataSet, string tableName)
        {
            if (!dataSet.Tables.Contains(tableName)) { return []; }
            return dataSet.Tables[tableName]!.Rows.Cast<DataRow>()
                .Where(row => row.RowState is not (DataRowState.Deleted or DataRowState.Detached));
        }

        /// <summary>
        /// Writes a value into a column of every live row that does not hold it yet, so rows that already do stay
        /// unchanged.
        /// </summary>
        internal static void Stamp(DataSet dataSet, string tableName, string fieldName, string value)
        {
            foreach (var row in LiveRows(dataSet, tableName)
                .Where(row => !string.Equals(ValueUtilities.CStr(row[fieldName]), value, StringComparison.Ordinal)))
            {
                row[fieldName] = value;
            }
        }

        /// <summary>Gets whether the value names exactly one defined action.</summary>
        internal static bool IsSingleAction(PermissionActions action)
        {
            int value = (int)action;
            return value > 0 && (value & (value - 1)) == 0 && Enum.IsDefined(action);
        }

        /// <summary>
        /// Adds the stored detail rows the payload does not carry, so the checks read the whole record.
        /// </summary>
        /// <param name="context">The save.</param>
        /// <param name="masterRow">The payload's master row.</param>
        /// <param name="idField">The master field that holds the record's id.</param>
        /// <param name="detailTables">The detail tables to complete.</param>
        /// <returns>The id the record is stored under, or <c>null</c> for a record the save adds.</returns>
        /// <remarks>
        /// The details name their record by its id, so the caller compares the payload's id with the returned one. The
        /// payload's own original value is no substitute: whoever sent the payload wrote that as well.
        /// </remarks>
        /// <exception cref="UserMessageException">The record is not stored, or no longer.</exception>
        internal static string? CompleteStoredRows(SaveContext context, DataRow masterRow, string idField, string[] detailTables)
        {
            if (masterRow.RowState == DataRowState.Added) { return null; }

            // Read without a scope filter: the save's own scope checks have already run, and the rows read here are
            // not returned to the caller.
            var rowId = ValueUtilities.CGuid(masterRow[SysFields.RowId]);
            var stored = rowId == Guid.Empty ? null : context.Repository.GetData(rowId);
            if (stored is null || stored.Tables[masterRow.Table.TableName] is not { Rows.Count: > 0 } storedMaster)
            {
                throw new UserMessageException(PolhemMessages.SaveConcurrencyConflict,
                    "The record was changed or deleted by someone else while it was open. Reload it and try again.");
            }
            AggregatedDetailCompletion.ImportMissingRows(context.DataSet, stored, detailTables);
            return ValueUtilities.CStr(storedMaster.Rows[0][idField]).Trim();
        }

        /// <summary>
        /// Resolves a message for the session's language, falling back to its English text, and fills in its
        /// arguments.
        /// </summary>
        internal static string Format(ILanguageService languageService, string customizeId, string lang,
            string fullKey, string englishText, params object[] arguments)
        {
            int dot = fullKey.IndexOf('.', StringComparison.Ordinal);
            string text = languageService.TryResolveLangText(customizeId, lang, fullKey[..dot], fullKey[(dot + 1)..], out var resolved)
                ? resolved
                : englishText;
            return string.Format(CultureInfo.CurrentCulture, text, arguments);
        }

        /// <summary>
        /// Evicts the company's permission snapshot and announces the change to other processes.
        /// </summary>
        /// <remarks>
        /// Local eviction comes first and does not depend on a cache-notify database; the announcement is
        /// best-effort on top of it, as in <see cref="Polhem.Business.AuditLog.AuditRuleBusinessObject"/>.
        /// </remarks>
        internal static void InvalidatePermissions(IServiceProvider services, Guid accessToken, string? companyId, ILogger? logger)
        {
            if (string.IsNullOrEmpty(companyId)) { return; }

            services.GetService<IRolePermissionService>()?.Remove(companyId);

            try
            {
                services.GetService<IRepositoryFactory>()?
                    .Create<IRolePermissionRepository>(accessToken)
                    .NotifyPermissionsChanged(companyId);
            }
            catch (DbException ex)
            {
                // The change has already committed, so failing here would report a successful save as an error.
                // Other processes keep their snapshot until it is read again; this one has already dropped it.
                LogNotifyFailure(logger, ex, companyId);
            }
            catch (InvalidOperationException ex)
            {
                // A missing or misconfigured cache-notify database is a deployment problem for the log, not a
                // reason to fail the operator's save.
                LogNotifyFailure(logger, ex, companyId);
            }
        }

        private static void LogNotifyFailure(ILogger? logger, Exception ex, string companyId)
            => logger?.LogError(ex, "Permission cache-notify announcement failed for company '{CompanyId}'.", companyId);
    }
}
