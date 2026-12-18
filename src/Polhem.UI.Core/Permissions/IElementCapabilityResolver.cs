using Polhem.Definition.Forms;
using Polhem.Definition.Settings;

namespace Polhem.UI.Core.Permissions
{
    /// <summary>
    /// Resolves the client-side capability of UI elements (commands and sensitive fields) from the
    /// permission snapshots. UI-agnostic and pure: every method takes its snapshot as a parameter
    /// (<see cref="Polhem.UI.Core.IUserContext.ProgramCapabilities"/> for commands,
    /// <see cref="Polhem.UI.Core.IUserContext.Capabilities"/> for fields) so the same logic
    /// serves every front end while each UI applies the result its own way.
    /// </summary>
    /// <remarks>
    /// A <c>null</c> snapshot means enforcement is inactive — every method returns the unrestricted
    /// result, leaving the UI unchanged. This is UX degradation only; the backend stays the
    /// authoritative security boundary.
    /// </remarks>
    public interface IElementCapabilityResolver
    {
        /// <summary>
        /// Returns whether a command of the form requiring the given action is permitted. Returns <c>true</c>
        /// (permitted) when the action is <see cref="PermissionActions.None"/> (untagged command) or the snapshot is
        /// <c>null</c>. Otherwise permitted when the snapshot's entry for the form's <see cref="FormSchema.ProgId"/>
        /// holds any of the requested action flags; a ProgId absent from the snapshot holds none.
        /// </summary>
        /// <param name="schema">The form schema whose function gates the command.</param>
        /// <param name="action">The action(s) the command requires (may combine flags, e.g. Create|Update).</param>
        /// <param name="programCapabilities">The per-function capability snapshot, or <c>null</c> when inactive.</param>
        bool CanPerform(FormSchema schema, PermissionActions action, IReadOnlyDictionary<string, PermissionActions>? programCapabilities);

        /// <summary>
        /// Resolves a field's capability from its <see cref="FormField.SensitiveCategory"/>. A field
        /// with <see cref="SensitiveCategory.None"/> (or an absent field, or a <c>null</c> snapshot)
        /// is unrestricted. A sensitive field is hidden without <c>Read</c> and read-only without
        /// <c>Update</c> on its well-known category model.
        /// </summary>
        /// <param name="schema">The form schema (single source of truth for field metadata).</param>
        /// <param name="fieldName">The field name to resolve.</param>
        /// <param name="tableName">The owning table name; empty resolves to the master table.</param>
        /// <param name="capabilities">The per-model capability snapshot, or <c>null</c> when inactive.</param>
        FieldCapability ResolveField(FormSchema schema, string fieldName, string tableName, IReadOnlyDictionary<string, PermissionActions>? capabilities);
    }
}
