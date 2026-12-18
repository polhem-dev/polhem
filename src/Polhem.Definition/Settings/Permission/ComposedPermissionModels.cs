namespace Polhem.Definition.Settings
{
    /// <summary>
    /// The permission models one company runs on: every model of the definition and of the company, with each
    /// registered function (ProgId) in exactly one of them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A ProgId's model is the first of: its membership in a company model; its membership in a definition model; a
    /// model whose id is the ProgId itself; the model its FormSchema names through
    /// <see cref="Polhem.Definition.Forms.FormSchema.PermissionModelId"/>; and finally an implicit model whose id is
    /// the ProgId. An implicit model can be granted the actions its function offers (<see cref="ProgramItem.Actions"/>),
    /// with the <see cref="ScopeStrategy.Inherit"/> scope. A company model replaces a definition model with the same id.
    /// </para>
    /// <para>
    /// <see cref="Compose"/> builds new model instances and does not change its inputs, which are usually cached
    /// definitions shared by every session. The result is meant to be cached in turn: do not change it after it is
    /// built.
    /// </para>
    /// </remarks>
    public sealed class ComposedPermissionModels
    {
        // Identifier keys → Ordinal (culture-invariant and fastest); see rules/code-style.md.
        private readonly Dictionary<string, string> _modelIdByProgId;
        private readonly Dictionary<string, PermissionActions> _offeredByProgId;

        private ComposedPermissionModels(
            PermissionModels models,
            Dictionary<string, string> modelIdByProgId,
            Dictionary<string, PermissionActions> offeredByProgId)
        {
            Models = models;
            _modelIdByProgId = modelIdByProgId;
            _offeredByProgId = offeredByProgId;
        }

        /// <summary>
        /// Gets the composed models. Each one's <see cref="PermissionModel.Members"/> lists the functions it
        /// controls, and no ProgId appears under two models.
        /// </summary>
        public PermissionModels Models { get; }

        /// <summary>
        /// Gets the id of the model that controls <paramref name="progId"/>. A ProgId that
        /// <see cref="ProgramSettings"/> does not register is its own model.
        /// </summary>
        /// <param name="progId">The ProgId of the function.</param>
        public string GetModelId(string progId)
        {
            ArgumentNullException.ThrowIfNull(progId);
            return _modelIdByProgId.TryGetValue(progId, out var modelId) ? modelId : progId;
        }

        /// <summary>
        /// Gets the actions <paramref name="progId"/> offers, as its <see cref="ProgramItem.Actions"/> declares
        /// them; <see cref="PermissionActions.None"/> for a ProgId that <see cref="ProgramSettings"/> does not
        /// register.
        /// </summary>
        /// <param name="progId">The ProgId of the function.</param>
        public PermissionActions GetOfferedActions(string progId)
        {
            ArgumentNullException.ThrowIfNull(progId);
            return _offeredByProgId.TryGetValue(progId, out var actions) ? actions : PermissionActions.None;
        }

        /// <summary>
        /// Gets the actions <paramref name="progId"/> offers that its model cannot grant. A ProgId with any such
        /// action is refused membership: <see cref="GetGrantableActions"/> gives it none.
        /// </summary>
        /// <param name="progId">The ProgId of the function.</param>
        public PermissionActions GetUncoveredActions(string progId)
        {
            var offered = GetOfferedActions(progId);
            var models = Models.Models;
            var modelId = GetModelId(progId);
            var modelActions = models != null && models.Contains(modelId) ? models[modelId].Actions : PermissionActions.None;
            return offered & ~modelActions;
        }

        /// <summary>
        /// Gets the actions a call on <paramref name="progId"/> can be granted: the actions it offers, or
        /// <see cref="PermissionActions.None"/> when its model cannot grant every one of them
        /// (<see cref="GetUncoveredActions"/>). A call also needs a role holding the action on the model.
        /// </summary>
        /// <param name="progId">The ProgId of the function.</param>
        public PermissionActions GetGrantableActions(string progId)
            => GetUncoveredActions(progId) == PermissionActions.None ? GetOfferedActions(progId) : PermissionActions.None;

        /// <summary>
        /// Gets the actions each registered ProgId can be used for by a session whose roles hold
        /// <paramref name="allowedByModel"/>: the actions it can be granted (<see cref="GetGrantableActions"/>) that the
        /// roles hold on its model. A ProgId with no such action is left out.
        /// </summary>
        /// <param name="allowedByModel">The actions the session's roles hold, by model id, as
        /// <see cref="Polhem.Definition.Identity.CompanyRolePermissions.GetAllowedByModel"/> returns them.</param>
        /// <returns>A new map from ProgId to actions, with ordinal keys.</returns>
        /// <remarks>
        /// This is the same decision the backend makes on each call, so a front end that degrades its commands from
        /// this map offers what the backend allows.
        /// </remarks>
        public Dictionary<string, PermissionActions> GetAllowedByProgId(IReadOnlyDictionary<string, PermissionActions> allowedByModel)
        {
            ArgumentNullException.ThrowIfNull(allowedByModel);
            var result = new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
            foreach (var progId in _offeredByProgId.Keys)
            {
                var held = allowedByModel.TryGetValue(GetModelId(progId), out var actions) ? actions : PermissionActions.None;
                var allowed = GetGrantableActions(progId) & held;
                if (allowed != PermissionActions.None) { result[progId] = allowed; }
            }
            return result;
        }

        /// <summary>
        /// Composes the models a company runs on.
        /// </summary>
        /// <param name="programs">The registered functions.</param>
        /// <param name="definition">The <see cref="PermissionModels"/> definition: the developer's models and their
        /// default members.</param>
        /// <param name="company">The company's own models and members; <c>null</c> when it has none.</param>
        /// <param name="legacyModelId">Returns the model id a ProgId's FormSchema names, for a ProgId that no member
        /// list claims; <c>null</c> when the caller does not read FormSchemas.</param>
        public static ComposedPermissionModels Compose(
            ProgramSettings programs,
            PermissionModels definition,
            PermissionModels? company,
            Func<string, string?>? legacyModelId)
        {
            ArgumentNullException.ThrowIfNull(programs);
            ArgumentNullException.ThrowIfNull(definition);

            var result = new PermissionModels();
            var models = result.Models!;
            var companyIds = new HashSet<string>(StringComparer.Ordinal);
            var memberSources = new List<(PermissionModel Source, PermissionModel Target)>();

            if (company?.Models != null)
            {
                foreach (var source in company.Models)
                {
                    if (models.Contains(source.ModelId)) { continue; }
                    memberSources.Add((source, AddCopy(models, source)));
                    companyIds.Add(source.ModelId);
                }
            }
            if (definition.Models != null)
            {
                foreach (var source in definition.Models)
                {
                    if (companyIds.Contains(source.ModelId) || models.Contains(source.ModelId)) { continue; }
                    memberSources.Add((source, AddCopy(models, source)));
                }
            }

            var modelIdByProgId = new Dictionary<string, string>(StringComparer.Ordinal);

            // Company models come first in memberSources, so a ProgId a company claims is not also
            // claimed by a definition model.
            foreach (var (source, target) in memberSources)
            {
                if (source.Members == null) { continue; }
                foreach (var member in source.Members)
                {
                    Claim(modelIdByProgId, target, member.ProgId);
                }
            }

            var offeredByProgId = new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
            var createdIds = new HashSet<string>(StringComparer.Ordinal);
            if (programs.Items != null)
            {
                foreach (var program in programs.Items)
                {
                    offeredByProgId[program.ProgId] = program.Actions;
                    if (modelIdByProgId.ContainsKey(program.ProgId)) { continue; }
                    ClaimUnlisted(models, modelIdByProgId, createdIds, program, legacyModelId);
                }
            }

            return new ComposedPermissionModels(result, modelIdByProgId, offeredByProgId);
        }

        // A ProgId that no member list claims: a model with its own id, then the model its FormSchema names, then
        // a new implicit model.
        private static void ClaimUnlisted(
            PermissionModelCollection models,
            Dictionary<string, string> modelIdByProgId,
            HashSet<string> createdIds,
            ProgramItem program,
            Func<string, string?>? legacyModelId)
        {
            string progId = program.ProgId;
            string? legacyId = models.Contains(progId) ? progId : legacyModelId?.Invoke(progId);
            string modelId = string.IsNullOrEmpty(legacyId) ? progId : legacyId;

            // A model the composition creates (an implicit model, or one a FormSchema names but the registry never
            // declared, whose grants applied by id) can be granted what its members offer. A declared model keeps
            // the actions it declares.
            if (!models.Contains(modelId))
            {
                models.Add(modelId, modelId == progId ? program.DisplayName : modelId);
                createdIds.Add(modelId);
            }
            var model = models[modelId];
            if (createdIds.Contains(modelId)) { AddMissingRules(model, program.Actions); }
            Claim(modelIdByProgId, model, progId);
        }

        private static void Claim(Dictionary<string, string> modelIdByProgId, PermissionModel model, string progId)
        {
            if (string.IsNullOrEmpty(progId) || !modelIdByProgId.TryAdd(progId, model.ModelId)) { return; }
            model.Members!.Add(progId);
        }

        private static PermissionModel AddCopy(PermissionModelCollection models, PermissionModel source)
        {
            var copy = models.Add(source.ModelId, source.DisplayName);
            if (source.Rules != null)
            {
                foreach (var rule in source.Rules) { copy.Rules!.Add(rule.Action, rule.Scope); }
            }
            return copy;
        }

        private static void AddMissingRules(PermissionModel model, PermissionActions actions)
        {
            var rules = model.Rules!;
            foreach (var action in Enum.GetValues<PermissionActions>())
            {
                if (action == PermissionActions.None || !actions.HasFlag(action)) { continue; }
                if (!rules.Contains(action.ToString())) { rules.Add(action); }
            }
        }
    }
}
