using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// Reports POLHEM2009, POLHEM2010 and POLHEM2011: permission model memberships that the run time ignores or
    /// refuses.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The run time reports none of these as an error. A member nothing registers grants nothing, a second
    /// membership is dropped, and a function whose model cannot grant every action it offers is refused every
    /// call. Each one surfaces as a form that some or every user is refused.
    /// </para>
    /// <para>
    /// The rules read the definitions alone. A company's own models, kept in its database, can move a function to
    /// another model; they cannot be seen here.
    /// </para>
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class PermissionModelMembershipAnalyzer : DefinitionFileAnalyzer
    {
        private static readonly DiagnosticDescriptor UnregisteredMember = new DiagnosticDescriptor(
            id: DiagnosticIds.UnregisteredPermissionModelMember,
            title: "Permission model member must be a registered function",
            messageFormat: "Permission model '{0}' lists member '{1}', which ProgramSettings.xml does not register, "
                         + "so the membership grants nothing. {2}.",
            category: "Polhem.Definition",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "A model's members are the functions its rules control. A ProgId the function registry "
                       + "does not list offers no action, so its membership has no effect.",
            helpLinkUri: null,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        private static readonly DiagnosticDescriptor DuplicateMember = new DiagnosticDescriptor(
            id: DiagnosticIds.DuplicatePermissionModelMember,
            title: "A ProgId must be a member of one permission model only",
            messageFormat: "Permission model '{0}' lists member '{1}', which model '{2}' already lists. The first "
                         + "model wins and this membership is ignored. Fix: remove '{1}' from one of the two models.",
            category: "Polhem.Definition",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Each function is controlled by exactly one model. A ProgId listed by a later model is "
                       + "dropped from it, so that model's rules do not apply to the function.",
            helpLinkUri: null,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        private static readonly DiagnosticDescriptor UncoveredAction = new DiagnosticDescriptor(
            id: DiagnosticIds.UncoveredFunctionAction,
            title: "A function's permission model must cover every action it offers",
            messageFormat: "Function '{0}' offers {1}, which the rules of its permission model '{2}' do not cover, so "
                         + "every call to '{0}' is refused. Fix: add a rule for each to model '{2}', or remove them "
                         + "from the function's Actions.",
            category: "Polhem.Definition",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "A function is granted only when its model's rules cover every action it offers. "
                       + "Otherwise it is refused membership, and no role can grant any of its actions.",
            helpLinkUri: null,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(UnregisteredMember, DuplicateMember, UncoveredAction);

        /// <inheritdoc />
        protected override void Analyze(CompilationAnalysisContext context)
        {
            var definitions = PermissionDefinitions.Create(context.Options.AdditionalFiles, context.CancellationToken);
            var models = definitions.Models;
            if (models is null)
                return;

            ReportMembers(context, definitions, models);
            ReportUncoveredActions(context, definitions);
        }

        private static void ReportMembers(
            CompilationAnalysisContext context,
            PermissionDefinitions definitions,
            XmlDefinitionFile models)
        {
            // Members are claimed ordinally, in document order, as the run time composes them.
            var ownerByProgId = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var model in definitions.ModelEntries)
            {
                foreach (var member in model.Members)
                {
                    context.CancellationToken.ThrowIfCancellationRequested();

                    if (ownerByProgId.TryGetValue(member.ProgId, out var owner))
                    {
                        if (!string.Equals(owner, model.ModelId, StringComparison.Ordinal))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                DuplicateMember, models.CreateLocation(member.Attribute), model.ModelId, member.ProgId, owner));
                        }

                        continue;
                    }

                    ownerByProgId[member.ProgId] = model.ModelId;

                    if (definitions.Programs is not null && !IsRegistered(definitions, member.ProgId))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            UnregisteredMember,
                            models.CreateLocation(member.Attribute),
                            model.ModelId,
                            member.ProgId,
                            BuildRegistrationAdvice(definitions, member.ProgId)));
                    }
                }
            }
        }

        private static void ReportUncoveredActions(CompilationAnalysisContext context, PermissionDefinitions definitions)
        {
            var programs = definitions.Programs;
            if (programs is null)
                return;

            foreach (var program in definitions.ProgramEntries)
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                // A function no model claims gets an implicit model that can grant whatever it offers.
                var model = definitions.FindModelOf(program.ProgId);
                if (model is null || program.ActionsAttribute is null)
                    continue;

                var uncovered = program.Actions.Where(action => !model.Actions.Contains(action)).ToList();
                if (uncovered.Count == 0)
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(
                    UncoveredAction,
                    programs.CreateLocation(program.ActionsAttribute),
                    program.ProgId,
                    string.Join(", ", uncovered.Select(action => $"'{action}'")),
                    model.ModelId));
            }
        }

        private static bool IsRegistered(PermissionDefinitions definitions, string progId)
            => definitions.FindProgram(progId, StringComparison.Ordinal) is not null
               || StartupRegisteredProgIds.All.Contains(progId, StringComparer.Ordinal);

        private static string BuildRegistrationAdvice(PermissionDefinitions definitions, string progId)
        {
            var casing = definitions.FindProgram(progId, StringComparison.OrdinalIgnoreCase)?.ProgId
                ?? StartupRegisteredProgIds.All.FirstOrDefault(id => string.Equals(id, progId, StringComparison.OrdinalIgnoreCase));
            return casing is not null
                ? $"ProgIds are compared ordinally, so casing must match exactly. Fix: change it to '{casing}'"
                : "Fix: register it in ProgramSettings.xml, or correct the ProgId";
        }
    }
}
