using System.Data.Common;
using Polhem.Business;
using Polhem.Business.Form;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Polhem.Hosting.Registry
{
    /// <summary>
    /// Hosted service that logs, once at startup, the stored forms that every call refuses because of how they are
    /// registered: forms <see cref="ProgramSettings"/> does not list, forms that offer no action, and forms that offer an
    /// action their permission model cannot grant.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A form business object authorizes an action only when its <see cref="ProgramItem"/> offers it and its permission
    /// model can grant it (<see cref="ComposedPermissionModels.GetGrantableActions"/>). A form that fails either is
    /// closed to every user whatever the roles are granted, which is what a forgotten registry entry looks like; the
    /// warning names the progIds so the definitions can be fixed. Finding such forms does not stop the host.
    /// </para>
    /// <para>
    /// The candidates are the form schemas the definition storage holds (<see cref="IDefineStorage.GetFormSchemaIds"/>),
    /// minus the reserved progIds whose business object is not a form. The models are composed from the definitions
    /// alone: a company's own models can still claim a form and change what its model grants, which only the company's
    /// grants decide at run time.
    /// </para>
    /// </remarks>
    internal sealed class RefusedFormWarningService : IHostedService
    {
        private readonly IDefineAccess _defineAccess;
        private readonly IDefineStorage _defineStorage;
        private readonly ILogger<RefusedFormWarningService> _logger;

        /// <summary>
        /// Initializes a new <see cref="RefusedFormWarningService"/>.
        /// </summary>
        /// <param name="defineAccess">Reads the registry, the permission models and the form schemas.</param>
        /// <param name="defineStorage">Lists the form schemas the deployment holds.</param>
        /// <param name="logger">Logger.</param>
        public RefusedFormWarningService(IDefineAccess defineAccess, IDefineStorage defineStorage,
            ILogger<RefusedFormWarningService> logger)
        {
            _defineAccess = defineAccess ?? throw new ArgumentNullException(nameof(defineAccess));
            _defineStorage = defineStorage ?? throw new ArgumentNullException(nameof(defineStorage));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc/>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (!_logger.IsEnabled(LogLevel.Warning)) { return Task.CompletedTask; }

            var refused = FindRefusedForms();
            if (refused.Unregistered.Count > 0)
            {
                _logger.LogWarning(
                    "Forms that ProgramSettings does not register are refused to every user: {ProgIds}. Register each one with the actions it offers.",
                    string.Join(", ", refused.Unregistered));
            }
            if (refused.WithoutActions.Count > 0)
            {
                _logger.LogWarning(
                    "Forms whose ProgramSettings entry declares no Actions offer nothing and are refused to every user: {ProgIds}.",
                    string.Join(", ", refused.WithoutActions));
            }
            if (refused.Uncovered.Count > 0)
            {
                _logger.LogWarning(
                    "Forms that offer actions their permission model cannot grant are refused to every user: {Forms}. Add the actions to the model's Rules, or move the form to a model that has them.",
                    string.Join(", ", refused.Uncovered.Select(form => $"{form.ProgId} ({form.Actions} on model '{form.ModelId}')")));
            }
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <summary>
        /// Finds the stored forms that every call refuses, by reason.
        /// </summary>
        internal RefusedForms FindRefusedForms()
        {
            var programs = ReadOrEmpty(_defineAccess.GetProgramSettings, () => new ProgramSettings());
            var definition = ReadOrEmpty(_defineAccess.GetPermissionModels, () => new PermissionModels());
            var composed = ComposedPermissionModels.Compose(programs, definition, null, LegacyModelId);

            var result = new RefusedForms();
            foreach (var progId in StoredFormIds().Where(IsFormProgId))
            {
                if (programs.Items?.Contains(progId) != true)
                {
                    result.Unregistered.Add(progId);
                    continue;
                }
                // The registry's spelling is the one the composition and the business object factory use.
                string registered = programs.Items[progId].ProgId;
                if (composed.GetOfferedActions(registered) == PermissionActions.None)
                {
                    result.WithoutActions.Add(registered);
                    continue;
                }
                var uncovered = composed.GetUncoveredActions(registered);
                if (uncovered != PermissionActions.None)
                {
                    result.Uncovered.Add((registered, composed.GetModelId(registered), uncovered));
                }
            }
            return result;
        }

        /// <summary>
        /// The form schemas the storage holds; empty, with a warning, when a database-backed storage cannot be read at
        /// startup.
        /// </summary>
        private IReadOnlyList<string> StoredFormIds()
        {
            try
            {
                return _defineStorage.GetFormSchemaIds();
            }
            catch (DbException ex)
            {
                _logger.LogWarning(ex, "The stored form schemas could not be listed, so none were checked against ProgramSettings.");
                return [];
            }
        }

        private static T ReadOrEmpty<T>(Func<T?> read, Func<T> empty) where T : class
        {
            try
            {
                return read() ?? empty();
            }
            catch (FileNotFoundException)
            {
                return empty();
            }
        }

        private static bool IsFormProgId(string progId)
        {
            var reserved = ReservedProgIds.Find(progId);
            return reserved == null || typeof(FormBusinessObject).IsAssignableFrom(reserved.ExpectedBaseType);
        }

        private string? LegacyModelId(string progId)
        {
            try
            {
                return _defineAccess.GetFormSchema(progId)?.PermissionModelId;
            }
            catch (FileNotFoundException)
            {
                // File-backed storage: a registry entry for a business object that has no form.
                return null;
            }
            catch (InvalidOperationException)
            {
                // Database-backed storage reports a missing definition this way.
                return null;
            }
        }

        /// <summary>
        /// The stored forms every call refuses, by reason.
        /// </summary>
        internal sealed class RefusedForms
        {
            /// <summary>Forms that <see cref="ProgramSettings"/> does not list.</summary>
            public List<string> Unregistered { get; } = [];

            /// <summary>Registered forms that offer no action.</summary>
            public List<string> WithoutActions { get; } = [];

            /// <summary>Registered forms that offer actions their model cannot grant.</summary>
            public List<(string ProgId, string ModelId, PermissionActions Actions)> Uncovered { get; } = [];
        }
    }
}
