using System.Runtime.CompilerServices;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.ObjectCaching.Services
{
    /// <summary>
    /// Composes a company's permission models from its role-permission snapshot and the
    /// <see cref="ProgramSettings"/> and <see cref="PermissionModels"/> definitions, and keeps the result until one
    /// of those changes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A result is kept for the snapshot instance it was built from, and is used again only while
    /// <see cref="IDefineAccess"/> returns the same definition instances. The caches hand out a new instance when
    /// the underlying data changes (a cache-notify bump for the snapshot, a save or file change for a definition),
    /// so a change is seen on the next call. A result dropped by the garbage collector together with its snapshot
    /// needs no eviction.
    /// </para>
    /// <para>
    /// A missing <see cref="ProgramSettings"/> registers no function, so every call is refused; a missing
    /// <see cref="PermissionModels"/> declares no model, so every function gets its implicit model.
    /// </para>
    /// <para>
    /// A FormSchema's <see cref="Polhem.Definition.Forms.FormSchema.PermissionModelId"/> is read when a result is
    /// built and is not tracked: changing it alone does not rebuild the result.
    /// </para>
    /// </remarks>
    public sealed class PermissionModelService : IPermissionModelService
    {
        private readonly IDefineAccess _defineAccess;
        private readonly IRolePermissionService _rolePermissions;
        private readonly ConditionalWeakTable<CompanyRolePermissions, Composition> _compositions = [];

        /// <summary>
        /// Initializes a new <see cref="PermissionModelService"/>.
        /// </summary>
        /// <param name="defineAccess">The definitions the models are composed from.</param>
        /// <param name="rolePermissions">The per-company snapshots that carry the company's own models.</param>
        public PermissionModelService(IDefineAccess defineAccess, IRolePermissionService rolePermissions)
        {
            _defineAccess = defineAccess ?? throw new ArgumentNullException(nameof(defineAccess));
            _rolePermissions = rolePermissions ?? throw new ArgumentNullException(nameof(rolePermissions));
        }

        /// <inheritdoc/>
        public ComposedPermissionModels? Get(string companyId)
        {
            if (string.IsNullOrEmpty(companyId)) { return null; }
            var snapshot = _rolePermissions.Get(companyId);
            if (snapshot == null) { return null; }

            var programs = ReadOrEmpty(_defineAccess.GetProgramSettings, s_noPrograms);
            var definition = ReadOrEmpty(_defineAccess.GetPermissionModels, s_noModels);
            if (_compositions.TryGetValue(snapshot, out var kept) &&
                ReferenceEquals(kept.Programs, programs) && ReferenceEquals(kept.Definition, definition))
            {
                return kept.Models;
            }

            // Two callers may compose the same inputs at once; both results are equal, and the last one is kept.
            var models = ComposedPermissionModels.Compose(
                programs, definition, snapshot.BuildPermissionModels(), GetLegacyModelId);
            _compositions.AddOrUpdate(snapshot, new Composition(programs, definition, models));
            return models;
        }

        // A host without the file registers no function, or declares no model: every call is refused, or every
        // function gets its implicit model. The shared empty instances keep a result reusable while the file is absent.
        private static readonly ProgramSettings s_noPrograms = new();
        private static readonly PermissionModels s_noModels = new();

        private static T ReadOrEmpty<T>(Func<T?> read, T empty) where T : class
        {
            try
            {
                return read() ?? empty;
            }
            catch (FileNotFoundException)
            {
                return empty;
            }
        }

        private string? GetLegacyModelId(string progId)
        {
            try
            {
                return _defineAccess.GetFormSchema(progId)?.PermissionModelId;
            }
            catch (FileNotFoundException)
            {
                // File-backed storage: a registered program that has no form.
                return null;
            }
            catch (InvalidOperationException)
            {
                // Database-backed storage reports a missing definition this way.
                return null;
            }
        }

        private sealed record Composition(ProgramSettings Programs, PermissionModels Definition, ComposedPermissionModels Models);
    }
}
