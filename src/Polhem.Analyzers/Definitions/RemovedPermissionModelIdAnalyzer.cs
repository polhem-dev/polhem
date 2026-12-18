using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Polhem.Analyzers.Definitions
{
    /// <summary>
    /// Reports POLHEM1009: a form schema still carries the removed <c>PermissionModelId</c> attribute.
    /// </summary>
    /// <remarks>
    /// The attribute no longer exists on the form schema type, so the definition reader skips it without a word.
    /// A form that relied on it is no longer bound to that model and falls to the model its ProgId names, or to an
    /// implicit model no role holds until someone grants it.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class RemovedPermissionModelIdAnalyzer : DefinitionFileAnalyzer
    {
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            id: DiagnosticIds.RemovedPermissionModelId,
            title: "FormSchema must not carry the removed PermissionModelId attribute",
            messageFormat: "FormSchema '{0}' declares PermissionModelId '{1}', which is no longer read. "
                         + "Fix: list '{0}' as a member of model '{1}' in PermissionModels.xml, then remove the attribute.",
            category: "Polhem.Definition",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "A form is bound to its permission model by the model's member list. The PermissionModelId "
                       + "attribute is ignored, so a form that relied on it is not in the model it names.",
            helpLinkUri: null,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

        /// <inheritdoc />
        protected override void Analyze(CompilationAnalysisContext context)
        {
            var definitions = DefinitionContext.Create(context.Options.AdditionalFiles, context.CancellationToken);

            foreach (var schema in definitions.FormSchemas)
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                var modelId = schema.Root.Attribute("PermissionModelId");
                if (modelId is null)
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    schema.CreateLocation(modelId),
                    schema.ProgId,
                    modelId.Value));
            }
        }
    }
}
